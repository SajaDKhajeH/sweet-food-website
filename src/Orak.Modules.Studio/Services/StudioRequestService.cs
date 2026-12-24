using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Time;

namespace Orak.Modules.Studio.Services;

/// <summary>The requests of the studio, as its staff takes care of them (STUDIO.md §4).</summary>
public sealed class StudioRequestService(
    OrakDbContext db,
    StudioRequestWriter writer,
    StudioMessages messages,
    IStaffDirectory staff,
    IStaffNames names,
    ICurrentUser user,
    IPermissionGuard guard,
    IAuditService audit,
    IOptions<StudioOptions> options,
    TimeProvider clock)
{
    /// <summary>Key in the details of a validation error: the property that caused it.</summary>
    public const string ErrorField = StudioErrors.Field;

    public const int PageSize = 25;

    private DateOnly Today => TehranTime.DayOf(clock.GetUtcNow());

    /// <param name="filter">What to show.</param>
    /// <param name="page">Counted from 1.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The newest first; those whose day has come by that day.</returns>
    public async Task<Result<StudioRequestPage>> ListAsync(StudioRequestFilter filter, int page, CancellationToken ct)
    {
        if (guard.Require(Permission.HandleSubmissions) is { IsSuccess: false } denied)
        {
            return Result.Failure<StudioRequestPage>(denied.Error!);
        }

        var requests = Filter(filter);
        var total = await requests.CountAsync(ct);
        var skip = (Math.Max(page, 1) - 1L) * PageSize;
        if (skip >= total)
        {
            return Result.Success(new StudioRequestPage([], total));
        }

        var ordered = filter.Queue == StudioRequestQueue.Due
            ? requests.OrderBy(r => r.FollowUpOn).ThenByDescending(r => r.CreatedAt)
            : requests.OrderByDescending(r => r.CreatedAt);
        return Result.Success(new StudioRequestPage(await ItemsAsync(ordered.ThenBy(r => r.Id).Skip((int)skip).Take(PageSize), ct), total));
    }

    /// <returns>The newest requests that have not ended.</returns>
    public async Task<Result<IReadOnlyList<StudioRequestItem>>> ListLatestAsync(int count, CancellationToken ct) =>
        guard.Require(Permission.HandleSubmissions) is { IsSuccess: false } denied
            ? Result.Failure<IReadOnlyList<StudioRequestItem>>(denied.Error!)
            : Result.Success(await ItemsAsync(
                Filter(new StudioRequestFilter(Queue: StudioRequestQueue.Open)).OrderByDescending(r => r.CreatedAt).ThenBy(r => r.Id).Take(count), ct));

    public async Task<Result<StudioRequestCounts>> CountAsync(CancellationToken ct) =>
        guard.Require(Permission.HandleSubmissions) is { IsSuccess: false } denied
            ? Result.Failure<StudioRequestCounts>(denied.Error!)
            : Result.Success(new StudioRequestCounts(
                await In(StudioRequestQueue.New).CountAsync(ct),
                await In(StudioRequestQueue.Open).CountAsync(ct),
                await In(StudioRequestQueue.Mine).CountAsync(ct),
                await In(StudioRequestQueue.Due).CountAsync(ct),
                await In(StudioRequestQueue.Unassigned).CountAsync(ct),
                await In(StudioRequestQueue.All).CountAsync(ct)));

    /// <returns>New ones and those whose day has come, for the menu on every page.</returns>
    public async Task<Result<int>> CountOpenAsync(CancellationToken ct)
    {
        var today = Today;
        return guard.Require(Permission.HandleSubmissions) is { IsSuccess: false } denied
            ? Result.Failure<int>(denied.Error!)
            : Result.Success(await db.Set<StudioRequest>().CountAsync(r => r.Status == StudioRequestStatus.New || r.FollowUpOn <= today, ct));
    }

    /// <summary>Whom requests can be given to.</summary>
    public async Task<Result<IReadOnlyList<StaffMember>>> ListStaffAsync(CancellationToken ct) =>
        guard.Require(Permission.HandleSubmissions) is { IsSuccess: false } denied
            ? Result.Failure<IReadOnlyList<StaffMember>>(denied.Error!)
            : Result.Success(await staff.ListAsync(ct));

    public async Task<Result<StudioRequestFile>> GetAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.HandleSubmissions) is { IsSuccess: false } denied)
        {
            return Result.Failure<StudioRequestFile>(denied.Error!);
        }

        if (await db.Set<StudioRequest>().AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct) is not { } request)
        {
            return Result.Failure<StudioRequestFile>(StudioErrors.NotFound);
        }

        var events = await db.Set<StudioRequestEvent>().AsNoTracking().Where(e => e.RequestId == id)
            .OrderBy(e => e.CreatedAt).ThenBy(e => e.Id).ToListAsync(ct);
        var people = await names.FindAsync(
            [.. events.Select(e => e.CreatedBy).Append(request.CreatedBy).Append(request.AssignedTo).OfType<Guid>().Distinct()], ct);
        var settings = await db.Set<StudioSettings>().AsNoTracking()
            .Select(s => new { s.LinkDays, s.SendsToAutomation }).SingleOrDefaultAsync(ct);
        return Result.Success(new StudioRequestFile(
            request.Id,
            request.ReferenceCode,
            request.Kind,
            request.Status,
            request.Source,
            request.FullName,
            request.Mobile,
            request.OfferingTitle,
            request.EventText,
            request.City,
            request.Message,
            request.AssignedTo,
            NameOf(request.AssignedTo),
            request.FollowUpOn,
            request.FollowUpOn <= Today,
            request.CreatedAt,
            NameOf(request.CreatedBy),
            [.. Enum.GetValues<StudioRequestStatus>().Where(s => StudioRequest.CanMove(request.Status, s) && MayMove(request.Status))],
            !StudioRequest.IsEnded(request.Status),
            request.Automation,
            request.AutomationReference,
            options.Value.AutomationAddress is not null && settings?.SendsToAutomation == true,
            await db.Set<StudioRequest>().CountAsync(r => r.Mobile == request.Mobile && r.Id != id, ct),
            await staff.ListAsync(ct),
            settings?.LinkDays ?? StudioSettings.DefaultLinkDays,
            await ListLinksAsync(id, ct),
            [.. events.Select(e => new StudioRequestStep(e.Kind, e.Note, NameOf(e.CreatedBy), e.CreatedAt))],
            await messages.ListAsync(id, ct),
            request.RowVersion));

        string? NameOf(Guid? person) => person is { } known ? people.GetValueOrDefault(known) : null;
    }

    /// <summary>Writes a request down that did not come by the site.</summary>
    /// <param name="formId">Of the form, so that a second click changes nothing.</param>
    /// <param name="source">How it came.</param>
    /// <param name="input">What the customer said.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result<Guid>> AddAsync(Guid formId, StudioRequestSource source, StudioRequestInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.HandleSubmissions) is { IsSuccess: false } denied)
        {
            return Result.Failure<Guid>(denied.Error!);
        }

        if (source == StudioRequestSource.Site || !Enum.IsDefined(source))
        {
            return Result.Failure<Guid>(StudioErrors.ChoiceInvalid.For(nameof(StudioRequestFile.Source)));
        }

        var validated = await StudioRequestValidator.ValidateAsync(db, input, ct);
        return validated.IsSuccess
            ? Result.Success((await writer.AddAsync(
                formId,
                source,
                validated.Value,
                ipHash: null,
                request =>
                {
                    // Whoever writes it down is talking to the customer.
                    request.MoveTo(StudioRequestStatus.InProgress);
                    request.AssignTo(user.UserId);
                    return Task.CompletedTask;
                },
                ct)).Id)
            : Result.Failure<Guid>(validated.Error!);
    }

    /// <param name="id">Of the request.</param>
    /// <param name="to">One of <see cref="StudioRequestFile.NextStatuses"/>.</param>
    /// <param name="note">Why, for the staff; may be empty.</param>
    /// <param name="version">What the user saw.</param>
    /// <param name="ct">Cancels the operation.</param>
    public Task<Result> MoveAsync(Guid id, StudioRequestStatus to, string? note, byte[] version, CancellationToken ct)
    {
        var fields = new StudioFields();
        var reason = fields.Text(note, StudioText.LongTextMaxLength, nameof(StudioRequestStep.Note));
        return ChangeAsync(
            id,
            version,
            request =>
            {
                if (fields.Error is { } error)
                {
                    return Task.FromResult(Result.Failure(error));
                }

                if (!StudioRequest.CanMove(request.Status, to))
                {
                    return Task.FromResult(Result.Failure(StudioErrors.StatusNotPossible));
                }

                if (!MayMove(request.Status))
                {
                    return Task.FromResult(guard.Require(Permission.ReopenSubmissions));
                }

                audit.Record(new AuditEntry(
                    "StudioRequest.StatusChanged",
                    nameof(StudioRequest),
                    id,
                    new Dictionary<string, string>
                    {
                        ["code"] = request.ReferenceCode,
                        ["from"] = request.Status.ToString(),
                        ["to"] = to.ToString(),
                    }));
                request.MoveTo(to);
                Note(id, StudioRequestEventKind.StatusChanged, to.ToString());
                if (reason is not null)
                {
                    Note(id, StudioRequestEventKind.Note, reason);
                }

                return Task.FromResult(Result.Success());
            },
            ct);
    }

    /// <summary>Gives it to somebody, who gets an SMS unless they took it themselves.</summary>
    /// <param name="id">Of the request.</param>
    /// <param name="person">Null for nobody.</param>
    /// <param name="version">What the user saw.</param>
    /// <param name="ct">Cancels the operation.</param>
    public Task<Result> AssignAsync(Guid id, Guid? person, byte[] version, CancellationToken ct) => ChangeAsync(
        id,
        version,
        async request =>
        {
            if (request.AssignedTo == person)
            {
                return Result.Success();
            }

            var member = person is null ? null : (await staff.ListAsync(ct)).SingleOrDefault(m => m.Id == person);
            if (person is not null && member is null)
            {
                return Result.Failure(StudioErrors.PersonNotFound.For(nameof(StudioRequestFile.AssignedTo)));
            }

            request.AssignTo(person);
            Note(id, StudioRequestEventKind.Assigned, member?.Name);
            audit.Record(new AuditEntry(
                "StudioRequest.Assigned",
                nameof(StudioRequest),
                id,
                new Dictionary<string, string> { ["code"] = request.ReferenceCode, ["to"] = person?.ToString() ?? "-" }));
            if (member is not null && member.Id != user.UserId)
            {
                await messages.AddAssignedAsync(request, member.Mobile, ct);
            }

            return Result.Success();
        },
        ct);

    /// <param name="id">Of the request.</param>
    /// <param name="day">In the Jalali calendar, as typed; empty for none.</param>
    /// <param name="version">What the user saw.</param>
    /// <param name="ct">Cancels the operation.</param>
    public Task<Result> FollowUpAsync(Guid id, string? day, byte[] version, CancellationToken ct) => ChangeAsync(
        id,
        version,
        request =>
        {
            DateOnly? on = null;
            if (!string.IsNullOrWhiteSpace(day))
            {
                if (!JalaliDate.TryParse(day, out var typed) || typed < Today || typed > Today.AddYears(2) || StudioRequest.IsEnded(request.Status))
                {
                    return Task.FromResult(Result.Failure(StudioErrors.DayInvalid.For(nameof(StudioRequestFile.FollowUpOn))));
                }

                on = typed;
            }

            if (on != request.FollowUpOn)
            {
                request.FollowUp(on);
                Note(id, StudioRequestEventKind.FollowUpSet, on is { } set ? JalaliDate.Format(set) : null);
            }

            return Task.FromResult(Result.Success());
        },
        ct);

    /// <summary>Notes something for the staff.</summary>
    public async Task<Result> AddNoteAsync(Guid id, string? note, CancellationToken ct)
    {
        if (guard.Require(Permission.HandleSubmissions) is { IsSuccess: false } denied)
        {
            return denied;
        }

        var fields = new StudioFields();
        var text = fields.Required(note, StudioText.LongTextMaxLength, nameof(StudioRequestStep.Note));
        if (fields.Error is { } error)
        {
            return Result.Failure(error);
        }

        db.ChangeTracker.Clear();
        if (!await db.Set<StudioRequest>().AnyAsync(r => r.Id == id, ct))
        {
            return Result.Failure(StudioErrors.NotFound);
        }

        Note(id, StudioRequestEventKind.Note, text);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    /// <summary>
    /// Corrects who it is. Links that were made for another number stop, because that number opens them and stands over
    /// the films.
    /// </summary>
    public Task<Result> CorrectAsync(Guid id, string? fullName, string? mobile, byte[] version, CancellationToken ct)
    {
        var fields = new StudioFields();
        var name = fields.Required(fullName, StudioText.ShortMaxLength, nameof(StudioRequestFile.FullName));
        var number = fields.Mobile(mobile, nameof(StudioRequestFile.Mobile));
        return ChangeAsync(
            id,
            version,
            async request =>
            {
                if (fields.Error is { } error)
                {
                    return Result.Failure(error);
                }

                if (request.FullName == name && request.Mobile == number)
                {
                    return Result.Success();
                }

                if (request.Mobile != number)
                {
                    // Also those that have expired: a link can be extended.
                    var now = clock.GetUtcNow();
                    foreach (var link in await db.Set<ViewingLink>()
                        .Where(l => l.RequestId == id && l.RevokedAt == null && l.Mobile != number).ToListAsync(ct))
                    {
                        link.Revoke(now);
                        Note(id, StudioRequestEventKind.LinkRevoked);
                    }

                    await messages.RedirectAsync(id, number, ct);
                }

                request.Correct(name, number);
                Note(id, StudioRequestEventKind.ContactCorrected);
                return Result.Success();
            },
            ct);
    }

    /// <summary>Tries again to send it to the automation system, or sends it there for the first time.</summary>
    public Task<Result> SendToAutomationAsync(Guid id, byte[] version, CancellationToken ct) => ChangeAsync(
        id,
        version,
        async request =>
        {
            if (options.Value.AutomationAddress is null || !await db.Set<StudioSettings>().AnyAsync(s => s.SendsToAutomation, ct))
            {
                return Result.Failure(StudioErrors.AutomationUnavailable);
            }

            if (request.Automation is AutomationState.NotSent or AutomationState.Failed)
            {
                request.QueueForAutomation(clock.GetUtcNow());
            }

            return Result.Success();
        },
        ct);

    /// <summary>Gives a message that failed one more try.</summary>
    public async Task<Result> RetryMessageAsync(Guid id, Guid messageId, CancellationToken ct) =>
        guard.Require(Permission.HandleSubmissions) is { IsSuccess: false } denied ? denied
        : await messages.TryRetryAsync(messageId, id, ct) ? Result.Success()
        : Result.Failure(StudioErrors.Conflict);

    /// <summary>For good, with its links, its history and its messages, also those that were not sent yet.</summary>
    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.DeleteSubmissions) is { IsSuccess: false } denied)
        {
            return denied;
        }

        db.ChangeTracker.Clear();
        if (await db.Set<StudioRequest>().SingleOrDefaultAsync(r => r.Id == id, ct) is not { } request)
        {
            return Result.Failure(StudioErrors.NotFound);
        }

        db.Remove(request);
        audit.Record(new AuditEntry(
            "StudioRequest.Deleted", nameof(StudioRequest), id, new Dictionary<string, string> { ["code"] = request.ReferenceCode }));
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.SaveChangesAsync(ct);
        await messages.DeleteAsync(id, ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    /// <summary>Changes a request, unless somebody else did so since the user saw it.</summary>
    internal async Task<Result> ChangeAsync(Guid id, byte[] version, Func<StudioRequest, Task<Result>> change, CancellationToken ct)
    {
        if (guard.Require(Permission.HandleSubmissions) is { IsSuccess: false } denied)
        {
            return denied;
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        if (await db.Set<StudioRequest>().SingleOrDefaultAsync(r => r.Id == id, ct) is not { } request)
        {
            return Result.Failure(StudioErrors.NotFound);
        }

        if (!request.RowVersion.AsSpan().SequenceEqual(version))
        {
            return Result.Failure(StudioErrors.Conflict);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var changed = await change(request);
        if (!changed.IsSuccess)
        {
            return changed;
        }

        if (db.ChangeTracker.HasChanges())
        {
            // The version of the request guards what belongs to it too, such as its links.
            db.Entry(request).Property(r => r.Status).IsModified = true;
        }

        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(StudioErrors.Conflict);
        }
    }

    internal void Note(Guid id, StudioRequestEventKind kind, string? note = null) => db.Add(new StudioRequestEvent(id, kind, note));

    /// <summary>What has ended is opened again by the owner only.</summary>
    private bool MayMove(StudioRequestStatus from) =>
        !StudioRequest.IsEnded(from) || guard.Require(Permission.ReopenSubmissions).IsSuccess;

    private IQueryable<StudioRequest> In(StudioRequestQueue queue)
    {
        var (requests, today, me) = (db.Set<StudioRequest>().AsNoTracking(), Today, user.UserId);
        var open = requests.Where(r => r.Status == StudioRequestStatus.New
            || r.Status == StudioRequestStatus.InProgress || r.Status == StudioRequestStatus.SamplesSent);
        return queue switch
        {
            StudioRequestQueue.New => requests.Where(r => r.Status == StudioRequestStatus.New),
            StudioRequestQueue.Open => open,
            StudioRequestQueue.Mine => open.Where(r => r.AssignedTo == me),
            StudioRequestQueue.Due => requests.Where(r => r.FollowUpOn <= today),
            StudioRequestQueue.Unassigned => open.Where(r => r.AssignedTo == null),
            _ => requests,
        };
    }

    private IQueryable<StudioRequest> Filter(StudioRequestFilter filter)
    {
        var requests = In(filter.Queue);
        if (filter.Status is { } status)
        {
            requests = requests.Where(r => r.Status == status);
        }

        if (filter.Kind is { } kind)
        {
            requests = requests.Where(r => r.Kind == kind);
        }

        if (filter.AssignedTo is { } person)
        {
            requests = requests.Where(r => r.AssignedTo == person);
        }

        var search = PersianText.Normalize(filter.Search);
        if (MobileNumber.TryNormalize(search, out var mobile))
        {
            return requests.Where(r => r.Mobile == mobile);
        }

        return search.Length == 0 ? requests : requests.Where(r => r.FullName.Contains(search) || r.ReferenceCode.Contains(search));
    }

    private async Task<IReadOnlyList<StudioRequestItem>> ItemsAsync(IQueryable<StudioRequest> requests, CancellationToken ct)
    {
        var rows = await requests.Select(r => new
        {
            Request = r,
            FirstOpenedAt = db.Set<ViewingLink>().Where(l => l.RequestId == r.Id).Min(l => l.FirstOpenedAt),
        }).ToListAsync(ct);
        var people = await names.FindAsync([.. rows.Select(r => r.Request.AssignedTo).OfType<Guid>().Distinct()], ct);
        return
        [
            .. rows.Select(r => new StudioRequestItem(
                r.Request.Id,
                r.Request.ReferenceCode,
                r.Request.Kind,
                r.Request.Status,
                r.Request.Source,
                r.Request.FullName,
                r.Request.Mobile,
                r.Request.OfferingTitle,
                r.Request.EventText,
                r.Request.AssignedTo is { } person ? people.GetValueOrDefault(person) : null,
                r.Request.FollowUpOn,
                r.Request.FollowUpOn <= Today,
                r.FirstOpenedAt,
                r.Request.CreatedAt)),
        ];
    }

    private async Task<IReadOnlyList<StudioRequestLink>> ListLinksAsync(Guid id, CancellationToken ct)
    {
        var links = await db.Set<ViewingLink>().AsNoTracking().Include(l => l.Films).Where(l => l.RequestId == id)
            .OrderByDescending(l => l.CreatedAt).ThenBy(l => l.Id).ToListAsync(ct);
        var filmIds = links.SelectMany(l => l.Films).Select(f => f.FilmId).Distinct().ToList();
        var titles = await db.Set<Film>().Where(f => filmIds.Contains(f.Id))
            .Select(f => new { f.Id, f.Title }).ToDictionaryAsync(f => f.Id, f => f.Title, ct);
        var result = new List<StudioRequestLink>();
        foreach (var link in links)
        {
            result.Add(new StudioRequestLink(
                link.Id,
                await messages.AddressOfAsync(link.Token, ct),
                link.Mobile,
                link.Message,
                link.CreatedAt,
                link.ExpiresAt,
                link.RevokedAt,
                link.RevokedAt is not null || link.ExpiresAt <= clock.GetUtcNow(),
                link.OpenCount,
                link.LastOpenedAt,
                [
                    .. link.Films.OrderBy(f => f.SortOrder).Select(f =>
                        new StudioRequestLinkFilm(f.FilmId, titles.GetValueOrDefault(f.FilmId, string.Empty), f.ViewCount, f.LastViewedAt)),
                ]));
        }

        return result;
    }
}
