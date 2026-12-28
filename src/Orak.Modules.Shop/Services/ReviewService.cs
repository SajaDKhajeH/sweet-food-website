using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;

namespace Orak.Modules.Shop.Services;

/// <summary>The reviews as the staff of the shop decides about them (F-SHP-69). What a buyer wrote is never changed here.</summary>
public sealed class ReviewService(OrakDbContext db, IPermissionGuard guard, IAuditService audit, ICacheInvalidationPublisher cache)
{
    public const int PageSize = 20;

    /// <summary>Key in the details of a validation error: the property that caused it.</summary>
    public const string ErrorField = ShopErrors.Field;

    /// <param name="status">Which ones.</param>
    /// <param name="page">Counted from 1. After the last one comes the last one: decisions make the list shorter.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>Of those that wait the oldest first, of the others the newest.</returns>
    public async Task<Result<ReviewPage>> ListAsync(ReviewStatus status, int page, CancellationToken ct)
    {
        if (guard.Require(Permission.ModerateReviews) is { IsSuccess: false } denied)
        {
            return Result.Failure<ReviewPage>(denied.Error!);
        }

        var all = db.Set<ProductReview>().AsNoTracking();
        var counts = await all.GroupBy(r => r.Status).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        var wanted = all.Where(r => r.Status == status);
        var sorted = status == ReviewStatus.Pending
            ? wanted.OrderBy(r => r.WrittenAt).ThenBy(r => r.Id)
            : wanted.OrderByDescending(r => r.WrittenAt).ThenByDescending(r => r.Id);
        var pageCount = Math.Max(1, (counts.GetValueOrDefault(status) + PageSize - 1) / PageSize);
        var ids = await sorted.Skip((Math.Clamp(page, 1, pageCount) - 1) * PageSize).Take(PageSize).Select(r => r.Id).ToListAsync(ct);
        var found = await all.Where(r => ids.Contains(r.Id))
            .Join(db.Set<OrderLine>(), r => r.OrderLineId, l => l.Id, (r, l) => new { Review = r, Line = l })
            .Join(
                db.Set<Order>(),
                x => x.Line.OrderId,
                o => o.Id,
                (x, o) => new ReviewItem(
                    x.Review.Id,
                    x.Review.ProductId,
                    x.Line.ProductName,
                    x.Line.ColorName,
                    x.Line.SizeName,
                    o.Id,
                    o.ReferenceCode,
                    x.Review.Rating,
                    x.Review.DisplayName,
                    x.Review.Fit,
                    x.Review.Text,
                    x.Review.Status,
                    x.Review.RejectReason,
                    x.Review.Reply,
                    x.Review.WrittenAt,
                    x.Review.RowVersion))
            .ToDictionaryAsync(r => r.Id, ct);
        return Result.Success(new ReviewPage([.. ids.Select(found.GetValueOrDefault).OfType<ReviewItem>()], counts));
    }

    /// <summary>For the menu and the home page.</summary>
    /// <returns>0 for somebody who may not decide about them.</returns>
    public async Task<int> CountWaitingAsync(CancellationToken ct) =>
        guard.Require(Permission.ModerateReviews).IsSuccess
            ? await db.Set<ProductReview>().CountAsync(r => r.Status == ReviewStatus.Pending, ct)
            : 0;

    /// <summary>Lets visitors see it.</summary>
    /// <param name="id">Of the review.</param>
    /// <param name="version">Of <see cref="ReviewItem.Version"/>: nobody publishes a text that nobody has read.</param>
    /// <param name="ct">Cancels the operation.</param>
    public Task<Result> ApproveAsync(Guid id, byte[] version, CancellationToken ct) =>
        DecideAsync(
            id, version, review => review.Approve(), details => new AuditEntry("ProductReview.Approved", nameof(ProductReview), id, details), ct);

    /// <summary>Keeps it from the site, or takes it away again. The buyer is told why.</summary>
    /// <param name="id">Of the review.</param>
    /// <param name="version">Of <see cref="ReviewItem.Version"/>.</param>
    /// <param name="reason">Required.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result> RejectAsync(Guid id, byte[] version, ReviewRejectReason? reason, CancellationToken ct) =>
        guard.Require(Permission.ModerateReviews) is { IsSuccess: false } denied ? denied
        : reason is { } chosen && Enum.IsDefined(chosen)
            ? await DecideAsync(
                id,
                version,
                review => review.Reject(chosen),
                details => new AuditEntry("ProductReview.Rejected", nameof(ProductReview), id, new Dictionary<string, string>(details) { ["reason"] = chosen.ToString() }),
                ct)
            : Result.Failure(ShopErrors.ReviewReasonRequired.For(nameof(ReviewItem.RejectReason)));

    /// <summary>Answers below the review, or takes the answer away. Does not publish a review that waits.</summary>
    /// <param name="id">Of the review.</param>
    /// <param name="version">Of <see cref="ReviewItem.Version"/>.</param>
    /// <param name="input">The answer.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result> ReplyAsync(Guid id, byte[] version, ReviewReplyInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (guard.Require(Permission.ModerateReviews) is { IsSuccess: false } denied)
        {
            return denied;
        }

        var fields = new CatalogFields();
        var reply = fields.Text(ReviewRules.Clean(input.Text), ReviewReplyInput.TextMaxLength, nameof(input.Text));
        return fields.Error is { } error
            ? Result.Failure(error)
            : await DecideAsync(
                id, version, review => review.Answer(reply), details => new AuditEntry("ProductReview.Replied", nameof(ProductReview), id, details), ct);
    }

    private async Task<Result> DecideAsync(
        Guid id, byte[] version, Action<ProductReview> decide, Func<Dictionary<string, string>, AuditEntry> record, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(version);
        if (guard.Require(Permission.ModerateReviews) is { IsSuccess: false } denied)
        {
            return denied;
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        if (await db.Set<ProductReview>().SingleOrDefaultAsync(r => r.Id == id, ct) is not { } review
            || !review.RowVersion.AsSpan().SequenceEqual(version))
        {
            return Result.Failure(ShopErrors.ReviewConflict);
        }

        var wasShown = review.Status == ReviewStatus.Approved;
        decide(review);
        if (!db.ChangeTracker.HasChanges())
        {
            return Result.Success();
        }

        if (wasShown || review.Status == ReviewStatus.Approved)
        {
            cache.Publish(CacheTags.Pages);
        }

        // Without the text: the log is kept for longer, and others read it.
        var line = await db.Set<OrderLine>().Where(l => l.Id == review.OrderLineId).Select(l => l.ProductName).SingleAsync(ct);
        var details = new Dictionary<string, string> { ["name"] = line, ["rating"] = review.Rating.ToString(System.Globalization.CultureInfo.InvariantCulture) };
        audit.Record(record(details));
        try
        {
            await db.SaveChangesAsync(ct);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return Result.Failure(ShopErrors.ReviewConflict);
        }
    }
}
