using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Platform.Services;

/// <summary>What the SuperAdmin decides for all sites, in the CMS. The sites follow within seconds.</summary>
public sealed class PlatformSettingsService(
    OrakDbContext db,
    ITenantContext tenantContext,
    IPermissionGuard guard,
    IAuditService audit,
    ICacheInvalidationPublisher cache,
    ILogger<PlatformSettingsService> logger)
{
    /// <summary>The detail of an error that names the property of <see cref="PlatformSettingsInput"/> it is about.</summary>
    public const string ErrorField = "field";

    /// <returns>The stored settings; an empty form if there are none yet.</returns>
    public async Task<Result<PlatformSettingsInput>> GetAsync(CancellationToken ct) =>
        guard.Require(Permission.ManagePlatform) is { IsSuccess: false } denied
            ? Result.Failure<PlatformSettingsInput>(denied.Error!)
            : Result.Success(ToInput(await db.Set<PlatformSettings>().AsNoTracking().SingleOrDefaultAsync(ct)));

    /// <returns>The settings as stored, to go on editing with.</returns>
    public async Task<Result<PlatformSettingsInput>> SaveAsync(PlatformSettingsInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.ManagePlatform) is { IsSuccess: false } denied)
        {
            return Result.Failure<PlatformSettingsInput>(denied.Error!);
        }

        var text = PersianText.Normalize(input.FooterCreditText);
        var link = PersianText.Normalize(input.FooterCreditLink) is { Length: > 0 } typed ? typed : null;
        List<Error> problems = [];
        if (text.Length is 0 or > PlatformSettings.FooterCreditTextMaxLength)
        {
            problems.Add(About(PlatformErrors.FooterCreditTextInvalid, nameof(input.FooterCreditText)));
        }

        if (link is not null && (link.Length > PlatformSettings.FooterCreditLinkMaxLength || !WebAddress.IsHttps(link)))
        {
            problems.Add(About(PlatformErrors.FooterCreditLinkInvalid, nameof(input.FooterCreditLink)));
        }

        if (problems is [var first, .. var others])
        {
            return Result.Failure<PlatformSettingsInput>(first with { Others = others });
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        var settings = await db.Set<PlatformSettings>().SingleOrDefaultAsync(ct);
        if (settings is null ? input.Version is not null : !settings.RowVersion.AsSpan().SequenceEqual(input.Version))
        {
            return Result.Failure<PlatformSettingsInput>(PlatformErrors.SettingsConflict);
        }

        var before = settings?.FooterCreditText;
        if (settings is null)
        {
            settings = PlatformSettings.Create(text, link);
            db.Add(settings);
        }
        else
        {
            settings.Credit(text, link);
        }

        if (db.Entry(settings).State == EntityState.Unchanged)
        {
            return Result.Success(ToInput(settings));
        }

        audit.Record(new AuditEntry(
            "PlatformSettings.FooterCreditChanged",
            nameof(PlatformSettings),
            settings.Id,
            before == text
                ? new Dictionary<string, string> { ["name"] = text, ["link"] = link ?? "-" }
                : new Dictionary<string, string> { ["from"] = before ?? "-", ["to"] = text, ["link"] = link ?? "-" }));

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e is DbUpdateConcurrencyException || before is null)
        {
            // Somebody else has saved meanwhile, perhaps the very first row.
            return Result.Failure<PlatformSettingsInput>(PlatformErrors.SettingsConflict);
        }

        await ForgetPagesOfAllSitesAsync(ct);
        await transaction.CommitAsync(ct);

        logger.LogInformation("Platform settings changed");
        return Result.Success(ToInput(settings));
    }

    // Each site has its own row in the log, written in its own scope (MULTITENANCY.md §3).
    private async Task ForgetPagesOfAllSitesAsync(CancellationToken ct)
    {
        foreach (var id in await db.Set<Tenant>().Where(t => t.Status == TenantStatus.Active).Select(t => t.Id).ToListAsync(ct))
        {
            using var scope = tenantContext.BeginScope(id);
            cache.Publish(CacheTags.Pages);
            await db.SaveChangesAsync(ct);
        }
    }

    private static Error About(Error problem, string field) =>
        problem with { Details = new Dictionary<string, string> { [ErrorField] = field } };

    private static PlatformSettingsInput ToInput(PlatformSettings? settings) => new()
    {
        FooterCreditText = settings?.FooterCreditText,
        FooterCreditLink = settings?.FooterCreditLink,
        Version = settings?.RowVersion,
    };
}
