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

/// <summary>
/// What the SuperAdmin decides for all sites, in the CMS. The sites follow within seconds, the help of the CMS at once.
/// </summary>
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
        var link = Typed(input.FooterCreditLink);
        var supportPhone = Typed(input.SupportPhone);
        var supportLink = Typed(input.SupportLink);
        List<Error> problems = [];
        if (text.Length is 0 or > PlatformSettings.FooterCreditTextMaxLength)
        {
            problems.Add(About(PlatformErrors.FooterCreditTextInvalid, nameof(input.FooterCreditText)));
        }

        if (link is not null && (link.Length > PlatformSettings.FooterCreditLinkMaxLength || !WebAddress.IsHttps(link)))
        {
            problems.Add(About(PlatformErrors.FooterCreditLinkInvalid, nameof(input.FooterCreditLink)));
        }

        if (supportPhone is not null && !TryReadPhone(ref supportPhone))
        {
            problems.Add(About(PlatformErrors.SupportPhoneInvalid, nameof(input.SupportPhone)));
        }

        if (supportLink is not null && (supportLink.Length > PlatformSettings.SupportLinkMaxLength || !WebAddress.IsHttps(supportLink)))
        {
            problems.Add(About(PlatformErrors.SupportLinkInvalid, nameof(input.SupportLink)));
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
        var isCreditChanged = before != text || settings?.FooterCreditLink != link;
        var isSupportChanged = settings?.SupportPhone != supportPhone || settings?.SupportLink != supportLink;
        if (!isCreditChanged && !isSupportChanged)
        {
            return Result.Success(ToInput(settings));
        }

        if (settings is null)
        {
            settings = PlatformSettings.Create(text, link);
            db.Add(settings);
        }
        else
        {
            settings.Credit(text, link);
        }

        settings.Support(supportPhone, supportLink);
        if (isCreditChanged)
        {
            audit.Record(new AuditEntry(
                "PlatformSettings.FooterCreditChanged",
                nameof(PlatformSettings),
                settings.Id,
                before == text
                    ? new Dictionary<string, string> { ["name"] = text, ["link"] = link ?? "-" }
                    : new Dictionary<string, string> { ["from"] = before ?? "-", ["to"] = text, ["link"] = link ?? "-" }));
        }

        if (isSupportChanged)
        {
            // Without the number: it may be the private one of a person.
            audit.Record(new AuditEntry(
                "PlatformSettings.SupportContactChanged",
                nameof(PlatformSettings),
                settings.Id,
                new Dictionary<string, string> { ["link"] = supportLink ?? "-" }));
        }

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

        if (isCreditChanged)
        {
            await ForgetPagesOfAllSitesAsync(ct);
        }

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

    private static string? Typed(string? value) => PersianText.Normalize(value) is { Length: > 0 } text ? text : null;

    // A mobile, or a landline with the code of its city.
    private static bool TryReadPhone(ref string phone)
    {
        if (MobileNumber.TryNormalize(phone, out var mobile))
        {
            phone = mobile;
            return true;
        }

        var digits = new string([.. phone.Where(c => !char.IsWhiteSpace(c) && c is not ('-' or '(' or ')'))]);
        phone = digits.StartsWith("+98", StringComparison.Ordinal) ? $"0{digits[3..]}" : digits;
        return phone.Length == PlatformSettings.SupportPhoneMaxLength && phone[0] == '0' && phone.All(char.IsAsciiDigit);
    }

    private static Error About(Error problem, string field) =>
        problem with { Details = new Dictionary<string, string> { [ErrorField] = field } };

    private static PlatformSettingsInput ToInput(PlatformSettings? settings) => new()
    {
        FooterCreditText = settings?.FooterCreditText,
        FooterCreditLink = settings?.FooterCreditLink,
        SupportPhone = settings?.SupportPhone,
        SupportLink = settings?.SupportLink,
        Version = settings?.RowVersion,
    };
}
