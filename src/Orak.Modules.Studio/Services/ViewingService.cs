using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Orak.Modules.Content.Services;
using Orak.Modules.Media.Services;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Messaging;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Studio.Services;

/// <summary>
/// Shows a customer the films chosen for them (ADR-0023, STUDIO.md §5). Every call looks the link up again, so one that is
/// over or was taken back stops at once, also in the middle of a film.
/// </summary>
public sealed class ViewingService(
    OrakDbContext db,
    ViewingCodes codes,
    ViewingCodeDelivery delivery,
    FilmStore files,
    IMediaReader media,
    ISmsSender sms,
    IOwnerContactReader contacts,
    ITenantContext tenantContext,
    IClientIpHashProvider clientIp,
    IDataProtectionProvider protection,
    TimeProvider clock,
    ILogger<ViewingService> logger)
{
    /// <summary>The template of every code to a customer; its text is in SHOP.md §10.</summary>
    public const string Template = "orak-login-code";

    private const string Purpose = "Orak.Studio.ViewingTicket";
    private const int MobileEndLength = 4;

    /// <returns>Null for a link that was never made.</returns>
    public async Task<ViewingDoor?> FindAsync(string token, CancellationToken ct)
    {
        if (await LinkAsync(token, ct) is not { } link)
        {
            return null;
        }

        var (left, shown) = codes.Describe(link.Id);
        return new ViewingDoor(IsOver(link), link.Mobile[^MobileEndLength..], link.Films.Count, link.ExpiresAt, left, shown);
    }

    /// <summary>Sends a code to the number of the link; an earlier one no longer works.</summary>
    public async Task<Result> SendCodeAsync(string token, CancellationToken ct)
    {
        if (await LinkAsync(token, ct) is not { } link || IsOver(link))
        {
            return Result.Failure(StudioErrors.LinkOver);
        }

        if (!await delivery.WorksAsync(ct))
        {
            return Result.Failure(StudioErrors.CodeNotSent);
        }

        var isShown = await delivery.IsShownAsync(ct);
        if (!isShown && !codes.TryCountSend(link.TenantId, link.Mobile, clientIp.GetIpHash()))
        {
            logger.LogWarning("Code of viewing link {LinkId} refused: too many requests", link.Id);
            return Result.Failure(StudioErrors.CodeTooOften);
        }

        var code = codes.New(link.Id, isShown);
        if (isShown)
        {
            return Result.Success();
        }

        var business = (await contacts.FindAsync(ct))?.BusinessName ?? tenantContext.Tenant!.Name;
        if ((await sms.SendAsync(new SmsMessage(link.Mobile, Template, code, Name: business), ct)).IsSuccess)
        {
            return Result.Success();
        }

        logger.LogError("Code of viewing link {LinkId} not sent", link.Id);
        return Result.Failure(StudioErrors.CodeNotSent);
    }

    /// <param name="token">Of the link.</param>
    /// <param name="code">As typed.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result<ViewingPass>> EnterCodeAsync(string token, string? code, CancellationToken ct)
    {
        if (await LinkAsync(token, ct) is not { } link || IsOver(link))
        {
            return Result.Failure<ViewingPass>(StudioErrors.LinkOver);
        }

        if (!codes.TryPass(link.Id, code))
        {
            logger.LogWarning("Code of viewing link {LinkId} is wrong", link.Id);
            return Result.Failure<ViewingPass>(StudioErrors.CodeInvalid);
        }

        var now = clock.GetUtcNow();
        await db.Set<ViewingLink>().Where(l => l.Id == link.Id).ExecuteUpdateAsync(
            s => s.SetProperty(l => l.OpenCount, l => l.OpenCount + 1).SetProperty(l => l.LastOpenedAt, now), ct);
        if (await db.Set<ViewingLink>().Where(l => l.Id == link.Id && l.FirstOpenedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.FirstOpenedAt, now), ct) == 1)
        {
            db.Add(new StudioRequestEvent(link.RequestId, StudioRequestEventKind.LinkOpened));
            await db.SaveChangesAsync(ct);
        }

        return Result.Success(new ViewingPass(Protector(link).Protect(link.Mobile), link.ExpiresAt));
    }

    /// <returns>Null unless the ticket opens the link now.</returns>
    public async Task<ViewingRoom?> OpenAsync(string token, string? ticket, CancellationToken ct)
    {
        if (await OpenedAsync(token, ticket, ct) is not { } link)
        {
            return null;
        }

        var films = await db.Set<ViewingLinkFilm>().AsNoTracking().Where(l => l.LinkId == link.Id)
            .OrderBy(l => l.SortOrder)
            .Join(db.Set<Film>(), l => l.FilmId, f => f.Id, (l, f) => new
            {
                f.Id,
                f.Title,
                f.Description,
                Offering = db.Set<Offering>().Where(o => o.Id == f.OfferingId).Select(o => o.Title).FirstOrDefault(),
                f.DurationSeconds,
                f.CoverMediaId,
                f.EmbedAddress,
            })
            .ToListAsync(ct);
        var covers = await media.FindAsync([.. films.Select(f => f.CoverMediaId).OfType<Guid>().Distinct()], ct);
        var name = await db.Set<StudioRequest>().Where(r => r.Id == link.RequestId).Select(r => r.FullName).SingleAsync(ct);
        return new ViewingRoom(
            name,
            link.Mobile,
            link.Message,
            link.ExpiresAt,
            [
                .. films.Select(f => new ViewingFilm(
                    f.Id,
                    f.Title,
                    f.Description,
                    f.Offering,
                    f.DurationSeconds,
                    f.CoverMediaId is { } cover ? covers.GetValueOrDefault(cover) : null,
                    f.EmbedAddress is { } address ? EmbedAddress.For(address, link.Mobile) : null)),
            ]);
    }

    /// <summary>Counts that the customer opened a film.</summary>
    public async Task CountViewAsync(string token, string? ticket, Guid filmId, CancellationToken ct)
    {
        if (await OpenedAsync(token, ticket, ct) is { } link)
        {
            var now = clock.GetUtcNow();
            await db.Set<ViewingLinkFilm>().Where(l => l.LinkId == link.Id && l.FilmId == filmId).ExecuteUpdateAsync(
                s => s.SetProperty(l => l.ViewCount, l => l.ViewCount + 1).SetProperty(l => l.LastViewedAt, now), ct);
        }
    }

    /// <returns>The file, for the caller to dispose; null unless the ticket opens the link now and the film belongs to it.</returns>
    public async Task<Stream?> OpenFilmAsync(string token, string? ticket, Guid filmId, CancellationToken ct) =>
        await OpenedAsync(token, ticket, ct) is { } link
        && link.Films.Any(f => f.FilmId == filmId)
        && await db.Set<Film>().Where(f => f.Id == filmId).Select(f => f.FileId).SingleOrDefaultAsync(ct) is { } file
            ? files.OpenRead(file)
            : null;

    private async Task<ViewingLink?> OpenedAsync(string token, string? ticket, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(ticket) || await LinkAsync(token, ct) is not { } link || IsOver(link))
        {
            return null;
        }

        try
        {
            return Protector(link).Unprotect(ticket) == link.Mobile ? link : null;
        }
        catch (CryptographicException)
        {
            // Written by somebody else, or for another link.
            return null;
        }
    }

    private async Task<ViewingLink?> LinkAsync(string token, CancellationToken ct) => token.Length != ViewingLink.TokenLength
        ? null
        : await db.Set<ViewingLink>().AsNoTracking().Include(l => l.Films).SingleOrDefaultAsync(l => l.Token == token, ct);

    private bool IsOver(ViewingLink link) => link.RevokedAt is not null || link.ExpiresAt <= clock.GetUtcNow();

    // Without an end of its own: the link says when it is over.
    private IDataProtector Protector(ViewingLink link) =>
        protection.CreateProtector(Purpose, link.TenantId.ToString("N"), link.Id.ToString("N"));
}
