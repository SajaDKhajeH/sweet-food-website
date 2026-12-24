using Microsoft.EntityFrameworkCore;
using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Shop.Services;

/// <summary>The garments a shop for clothing sews to measure, as its staff handles them (SHOP.md §12.7).</summary>
public sealed class SewingService(
    OrakDbContext db,
    IPrivateImages images,
    IMediaUsageWriter usage,
    IStaffNames staff,
    IPermissionGuard guard,
    IAuditService audit,
    TenantModules modules)
{
    public const int PageSize = 25;

    /// <summary>Key in the details of a validation error: the property that caused it.</summary>
    public const string ErrorField = ShopErrors.Field;

    /// <param name="queue">What to show.</param>
    /// <param name="page">Counted from 1.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>Those that were paid first come first.</returns>
    public async Task<Result<SewingPage>> ListAsync(SewingQueue queue, int page, CancellationToken ct)
    {
        if (Refuse() is { } refused)
        {
            return Result.Failure<SewingPage>(refused);
        }

        var garments = SewingReader.Garments(db)
            .Join(
                db.Set<Order>().Where(o =>
                    (o.Status == OrderStatus.Paid || o.Status == OrderStatus.Preparing) && o.Source != OrderSource.InStore),
                l => l.OrderId,
                o => o.Id,
                (l, o) => new
                {
                    Line = l,
                    Order = o,
                    Stage = db.Set<SewingStep>().Where(s => s.OrderLineId == l.Id).Max(s => (SewingStage?)s.Stage),
                });
        var byStage = await garments.GroupBy(g => g.Stage).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var counts = byStage.ToDictionary(g => g.Key is { } stage ? (SewingQueue)stage : SewingQueue.Waiting, g => g.Count);
        counts[SewingQueue.All] = byStage.Sum(g => g.Count);

        SewingStage? wanted = queue == SewingQueue.Waiting ? null : (SewingStage)queue;
        var found = await garments
            .Where(g => queue == SewingQueue.All || g.Stage == wanted)
            .OrderBy(g => g.Order.PaidAt).ThenBy(g => g.Order.Id).ThenBy(g => g.Line.LineNumber)
            .Skip((Math.Max(page, 1) - 1) * PageSize).Take(PageSize)
            .Select(g => new
            {
                Job = new SewingJob(
                    g.Line.Id,
                    g.Order.Id,
                    g.Order.ReferenceCode,
                    g.Order.FullName,
                    g.Line.ProductName,
                    g.Line.ColorName,
                    g.Line.Quantity,
                    MeasureValues.Parse(g.Line.Measures),
                    g.Stage,
                    g.Order.PaidAt ?? g.Order.CreatedAt,
                    g.Order.RestRial / ShopProductValidator.RialPerToman),
                ReachedAt = db.Set<SewingStep>().Where(s => s.OrderLineId == g.Line.Id && s.Stage == g.Stage)
                    .Select(s => (DateTimeOffset?)s.CreatedAt).FirstOrDefault(),
            })
            .ToListAsync(ct);
        return Result.Success(new SewingPage([.. found.Select(f => f.Job with { Since = f.ReachedAt ?? f.Job.Since })], counts));
    }

    /// <returns>The garments of an order that are sewn to measure; none for any other order.</returns>
    public async Task<Result<IReadOnlyList<SewingGarment>>> GetAsync(Guid orderId, CancellationToken ct)
    {
        if (Refuse() is { } refused)
        {
            return Result.Failure<IReadOnlyList<SewingGarment>>(refused);
        }

        var lines = await db.Set<OrderLine>().AsNoTracking()
            .Where(l => l.OrderId == orderId && l.SizeName == SizeNames.MadeToMeasure)
            .OrderBy(l => l.LineNumber)
            .Select(l => new
            {
                l.Id,
                l.ProductName,
                l.ColorName,
                IsOpen = SewingReader.Garments(db).Any(g => g.Id == l.Id)
                    && db.Set<Order>().Any(o => o.Id == orderId && (o.Status == OrderStatus.Paid || o.Status == OrderStatus.Preparing)),
            })
            .ToListAsync(ct);
        if (lines.Count == 0)
        {
            return Result.Success<IReadOnlyList<SewingGarment>>([]);
        }

        var ids = lines.Select(l => l.Id).ToList();
        var steps = await db.Set<SewingStep>().AsNoTracking().Include(s => s.Photos)
            .Where(s => ids.Contains(s.OrderLineId))
            .ToListAsync(ct);
        var names = await staff.FindAsync([.. steps.Select(s => s.CreatedBy).OfType<Guid>().Distinct()], ct);
        return Result.Success<IReadOnlyList<SewingGarment>>(
        [
            .. lines.Select(l => new SewingGarment(
                l.Id,
                l.ProductName,
                l.ColorName,
                l.IsOpen,
                [
                    .. steps.Where(s => s.OrderLineId == l.Id).OrderByDescending(s => s.Stage).Select(s => new SewingGarmentStep(
                        s.Id,
                        s.Stage,
                        s.CreatedAt,
                        s.CreatedBy is { } actor ? names.GetValueOrDefault(actor) : null,
                        s.Note,
                        [.. s.Photos.OrderBy(p => p.SortOrder).Select(p => p.MediaAssetId)],
                        s.RowVersion)),
                ])),
        ]);
    }

    /// <summary>
    /// Notes that a garment reached a stage, and tells the buyer. The first one of an order that was only paid also begins
    /// its preparation.
    /// </summary>
    /// <param name="lineId">Of the order.</param>
    /// <param name="input">A stage after the one the garment is at; some may be left out.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>Every problem, each with its <see cref="ErrorField"/>.</returns>
    public async Task<Result> RecordAsync(Guid lineId, SewingStepInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (Refuse() is { } refused)
        {
            return Result.Failure(refused);
        }

        var fields = new CatalogFields();
        if (input.Stage is not { } stage || !Enum.IsDefined(stage))
        {
            stage = default;
            fields.Fail(ShopErrors.SewingStageRequired, nameof(input.Stage));
        }

        var (note, photos) = Read(input, fields);
        if (fields.Error is { } error)
        {
            return Result.Failure(error);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await LockOrderAsync(db.Set<OrderLine>().Where(l => l.Id == lineId), ct) is not { } order)
        {
            return Result.Failure(ShopErrors.SewingNotFound);
        }

        if (!IsOpen(order) || !await SewingReader.Garments(db).AnyAsync(l => l.Id == lineId, ct))
        {
            return Result.Failure(ShopErrors.SewingClosed);
        }

        // Somebody else may have been quicker.
        if (await db.Set<SewingStep>().AnyAsync(s => s.OrderLineId == lineId && s.Stage >= stage, ct))
        {
            return Result.Failure(ShopErrors.SewingConflict);
        }

        var step = new SewingStep(lineId, stage);
        step.Tell(note, photos);
        if (!await ShowsAsync(step, ct))
        {
            return Result.Failure(ShopErrors.SewingPhotoGone.For(nameof(input.Photos)));
        }

        db.Add(step);
        audit.Record(new AuditEntry("SewingStep.Recorded", nameof(SewingStep), step.Id, DetailsOf(order, step)));
        if (order.TryAdvance(OrderStatus.Preparing, null))
        {
            db.Add(new OrderEvent(order.Id, OrderEventKind.Preparing));
            audit.Record(new AuditEntry(
                "Order.StatusChanged",
                nameof(Order),
                order.Id,
                new Dictionary<string, string> { ["code"] = order.ReferenceCode, ["status"] = nameof(OrderStatus.Preparing) }));
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    /// <summary>
    /// Changes what the buyer is told about a stage. Always possible: a buyer may want a photo to be taken away after the
    /// parcel arrived.
    /// </summary>
    /// <param name="stepId">Of the step.</param>
    /// <param name="input">Its stage does not count.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>Every problem, each with its <see cref="ErrorField"/>.</returns>
    public async Task<Result> UpdateAsync(Guid stepId, SewingStepInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (Refuse() is { } refused)
        {
            return Result.Failure(refused);
        }

        var fields = new CatalogFields();
        var (note, photos) = Read(input, fields);
        if (fields.Error is { } error)
        {
            return Result.Failure(error);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await LockOrderAsync(LineOf(stepId), ct) is not { } order
            || await db.Set<SewingStep>().Include(s => s.Photos).SingleOrDefaultAsync(s => s.Id == stepId, ct) is not { } step)
        {
            return Result.Failure(ShopErrors.SewingConflict);
        }

        if (input.Version is null || !step.RowVersion.AsSpan().SequenceEqual(input.Version))
        {
            return Result.Failure(ShopErrors.SewingConflict);
        }

        db.AddRange(step.Tell(note, photos));
        if (!await ShowsAsync(step, ct))
        {
            return Result.Failure(ShopErrors.SewingPhotoGone.For(nameof(input.Photos)));
        }

        // Photos have rows of their own, and somebody who has the form open must notice that they changed as well.
        db.Entry(step).Property(s => s.Note).IsModified = true;
        audit.Record(new AuditEntry("SewingStep.Changed", nameof(SewingStep), step.Id, DetailsOf(order, step)));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    /// <summary>
    /// Takes back the latest stage of a garment, for one that was recorded by mistake. Its photos go, too. An order whose
    /// preparation began with it stays in preparation.
    /// </summary>
    public async Task<Result> UndoAsync(Guid stepId, CancellationToken ct)
    {
        if (Refuse() is { } refused)
        {
            return Result.Failure(refused);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await LockOrderAsync(LineOf(stepId), ct) is not { } order
            || await db.Set<SewingStep>().Include(s => s.Photos).SingleOrDefaultAsync(s => s.Id == stepId, ct) is not { } step)
        {
            return Result.Failure(ShopErrors.SewingConflict);
        }

        if (!IsOpen(order))
        {
            return Result.Failure(ShopErrors.SewingClosed);
        }

        if (await db.Set<SewingStep>().AnyAsync(s => s.OrderLineId == step.OrderLineId && s.Stage > step.Stage, ct))
        {
            return Result.Failure(ShopErrors.SewingConflict);
        }

        await usage.SetAsync(nameof(SewingStep), stepId, [], ct, arePrivate: true);
        db.Remove(step);
        audit.Record(new AuditEntry("SewingStep.Undone", nameof(SewingStep), step.Id, DetailsOf(order, step)));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    /// <summary>Stores a photo for <see cref="SewingStepInput.Photos"/>. One that no step takes is removed a day later.</summary>
    /// <returns>Its id, or why it was refused.</returns>
    public async Task<Result<Guid>> UploadPhotoAsync(string fileName, Stream content, CancellationToken ct) =>
        Refuse() is { } refused ? Result.Failure<Guid>(refused) : await images.UploadAsync(fileName, content, ct);

    /// <summary>A photo for the staff, also one that no step has yet. The caller disposes the content.</summary>
    public async Task<MediaFile?> OpenPhotoAsync(Guid photo, string variant, bool acceptsWebp, CancellationToken ct) =>
        Refuse() is null ? await images.OpenAsync(photo, variant, acceptsWebp, ct) : null;

    private static bool IsOpen(Order order) => order.Status is OrderStatus.Paid or OrderStatus.Preparing;

    private static (string? Note, IReadOnlyList<Guid> Photos) Read(SewingStepInput input, CatalogFields fields)
    {
        var note = fields.Text(input.Note, SewingStepInput.NoteMaxLength, nameof(input.Note));
        var photos = input.Photos.Distinct().ToList();
        if (photos.Count > SewingStepInput.MaxPhotos)
        {
            fields.Fail(ShopErrors.TooManySewingPhotos, nameof(input.Photos));
        }

        return (note, photos);
    }

    private static Dictionary<string, string> DetailsOf(Order order, SewingStep step) =>
        new() { ["code"] = order.ReferenceCode, ["stage"] = step.Stage.ToString() };

    private IQueryable<OrderLine> LineOf(Guid stepId) =>
        db.Set<OrderLine>().Where(l => db.Set<SewingStep>().Any(s => s.Id == stepId && s.OrderLineId == l.Id));

    /// <summary>
    /// The order of a garment. Until the commit nobody else can ship or cancel it, or record a stage of one of its garments.
    /// </summary>
    private async Task<Order?> LockOrderAsync(IQueryable<OrderLine> line, CancellationToken ct)
    {
        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        var id = await line.Where(l => l.SizeName == SizeNames.MadeToMeasure).Select(l => l.OrderId).SingleOrDefaultAsync(ct);
        if (id == Guid.Empty)
        {
            return null;
        }

        await OrderPlacement.LockAsync(db, id, ct);
        return await db.Set<Order>().SingleAsync(o => o.Id == id, ct);
    }

    /// <summary>Tells the media module which photos the step has.</summary>
    /// <returns>False when one is not there any more, or belongs to another step.</returns>
    private async Task<bool> ShowsAsync(SewingStep step, CancellationToken ct)
    {
        var ids = step.Photos.Select(p => p.MediaAssetId).ToList();
        return !await db.Set<SewingPhoto>().AnyAsync(p => ids.Contains(p.MediaAssetId) && p.SewingStepId != step.Id, ct)
            && await usage.SetAsync(nameof(SewingStep), step.Id, ids, ct, arePrivate: true);
    }

    private Error? Refuse() =>
        guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied ? denied.Error!
        : modules.Lacks(VerticalModule.Clothing) ? ShopErrors.SewingNotFound
        : null;
}
