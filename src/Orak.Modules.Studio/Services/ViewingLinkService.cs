using Microsoft.EntityFrameworkCore;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Studio.Services;

/// <summary>Makes and ends the private links to films (STUDIO.md §5). Whoever takes care of requests may.</summary>
public sealed class ViewingLinkService(
    OrakDbContext db, StudioRequestService requests, StudioMessages messages, IAuditService audit, TimeProvider clock)
{
    /// <summary>Makes a link for the number of the request; the request then counts as answered.</summary>
    /// <param name="requestId">Of the request.</param>
    /// <param name="input">The form.</param>
    /// <param name="version">Of the request, as the user saw it.</param>
    /// <param name="ct">Cancels the operation.</param>
    public Task<Result> CreateAsync(Guid requestId, ViewingLinkInput input, byte[] version, CancellationToken ct)
    {
        var fields = new StudioFields();
        var films = input.FilmIds.Distinct().ToList();
        if (films.Count is 0 or > ViewingLinkInput.MaxFilms)
        {
            fields.Fail(StudioErrors.FilmsRequired, nameof(input.FilmIds));
        }

        var days = ReadDays(input.Days, fields);
        var message = fields.Text(input.Message, StudioText.TextMaxLength, nameof(input.Message));
        return requests.ChangeAsync(
            requestId,
            version,
            async request =>
            {
                if (fields.Error is { } error)
                {
                    return Result.Failure(error);
                }

                if (StudioRequest.IsEnded(request.Status))
                {
                    return Result.Failure(StudioErrors.StatusNotPossible);
                }

                if (await db.Set<Film>().CountAsync(f => films.Contains(f.Id), ct) != films.Count)
                {
                    return Result.Failure(StudioErrors.FilmsRequired.For(nameof(input.FilmIds)));
                }

                var link = new ViewingLink(requestId, request.Mobile, message, clock.GetUtcNow().AddDays(days), films);
                db.Add(link);
                requests.Note(requestId, StudioRequestEventKind.LinkCreated);
                audit.Record(new AuditEntry("ViewingLink.Created", nameof(ViewingLink), link.Id, Facts(request)));
                if (request.Status != StudioRequestStatus.SamplesSent)
                {
                    request.MoveTo(StudioRequestStatus.SamplesSent);
                    requests.Note(requestId, StudioRequestEventKind.StatusChanged, nameof(StudioRequestStatus.SamplesSent));
                }

                if (input.SendsSms && await messages.AddressOfAsync(link.Token, ct) is { } address)
                {
                    await messages.AddLinkAsync(request, address, ct);
                }

                return Result.Success();
            },
            ct);
    }

    /// <summary>Lets a link work for so many days from now, also one that has expired.</summary>
    public Task<Result> ExtendAsync(Guid requestId, Guid linkId, string? days, byte[] version, CancellationToken ct)
    {
        var fields = new StudioFields();
        var count = ReadDays(days, fields);
        return ChangeAsync(
            requestId,
            linkId,
            version,
            fields,
            (link, request) =>
            {
                link.ExtendTo(clock.GetUtcNow().AddDays(count));
                requests.Note(requestId, StudioRequestEventKind.LinkExtended);
                audit.Record(new AuditEntry("ViewingLink.Extended", nameof(ViewingLink), linkId, Facts(request)));
            },
            ct);
    }

    /// <summary>Ends a link at once and for good.</summary>
    public Task<Result> RevokeAsync(Guid requestId, Guid linkId, byte[] version, CancellationToken ct) =>
        ChangeAsync(
            requestId,
            linkId,
            version,
            new StudioFields(),
            (link, request) =>
            {
                link.Revoke(clock.GetUtcNow());
                requests.Note(requestId, StudioRequestEventKind.LinkRevoked);
                audit.Record(new AuditEntry("ViewingLink.Revoked", nameof(ViewingLink), linkId, Facts(request)));
            },
            ct);

    private Task<Result> ChangeAsync(
        Guid requestId,
        Guid linkId,
        byte[] version,
        StudioFields fields,
        Action<ViewingLink, StudioRequest> change,
        CancellationToken ct) => requests.ChangeAsync(
            requestId,
            version,
            async request =>
            {
                if (fields.Error is { } error)
                {
                    return Result.Failure(error);
                }

                if (await db.Set<ViewingLink>().SingleOrDefaultAsync(l => l.Id == linkId && l.RequestId == requestId, ct) is not { RevokedAt: null } link)
                {
                    return Result.Failure(StudioErrors.LinkOver);
                }

                change(link, request);
                return Result.Success();
            },
            ct);

    private static Dictionary<string, string> Facts(StudioRequest request) => new() { ["code"] = request.ReferenceCode };

    private static int ReadDays(string? typed, StudioFields fields)
    {
        if (PersianNumber.TryParse(typed, out var days) && days == Math.Truncate(days) && days is >= 1 and <= StudioSettingsInput.MaxLinkDays)
        {
            return (int)days;
        }

        fields.Fail(StudioErrors.LinkDaysInvalid, nameof(ViewingLinkInput.Days));
        return StudioSettings.DefaultLinkDays;
    }
}
