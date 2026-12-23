using Microsoft.EntityFrameworkCore;
using Orak.Modules.Content.Domain;
using Orak.Modules.Media.Services;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Content.Services;

/// <summary>The settings page of the CMS. For the tenant owner only (SECURITY.md §3).</summary>
public sealed class SiteSettingsService(
    OrakDbContext db,
    ITenantContext tenantContext,
    IPermissionGuard guard,
    IAuditService audit,
    IMediaReader media,
    IMediaUsageWriter mediaUsage,
    ICacheInvalidationPublisher cache)
{
    /// <summary>Key in the details of a validation error: the property or social network that caused it.</summary>
    public const string ErrorField = "field";

    /// <summary>Shown in the form while the owner has not chosen a colour.</summary>
    public const string DefaultPrimaryColor = ThemeColor.DefaultPrimary;

    /// <summary>Whether a site can have this main colour: white text on it, and the colour on white, can be read.</summary>
    /// <param name="color">As <c>#rrggbb</c>.</param>
    public static bool IsColorReadable(string color) => ThemeColor.IsValid(color) && ThemeColor.IsReadableWithWhite(color);

    public async Task<Result<SiteSettingsInput>> GetAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.EditSiteSettings) is { IsSuccess: false } denied)
        {
            return Result.Failure<SiteSettingsInput>(denied.Error!);
        }

        var settings = await db.Set<SiteSettings>().AsNoTracking().SingleOrDefaultAsync(ct);
        return Result.Success(settings is null
            ? new SiteSettingsInput { BusinessName = tenantContext.Tenant!.Name }
            : ToInput(settings));
    }

    /// <returns>The settings as stored, to go on editing with.</returns>
    public async Task<Result<SiteSettingsInput>> SaveAsync(SiteSettingsInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.EditSiteSettings) is { IsSuccess: false } denied)
        {
            return Result.Failure<SiteSettingsInput>(denied.Error!);
        }

        var values = SiteSettingsValidator.Validate(input);
        if (!values.IsSuccess)
        {
            return Result.Failure<SiteSettingsInput>(values.Error!);
        }

        if (values.Value.LogoMediaId is { } logo && (await media.FindAsync([logo], ct)).Count == 0)
        {
            return LogoNotFound();
        }

        // A circuit keeps one context for its whole life: without this, a row read earlier or a save that failed
        // would come back here.
        db.ChangeTracker.Clear();

        var settings = await db.Set<SiteSettings>().SingleOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = SiteSettings.Create(values.Value);
            db.Add(settings);
        }
        else if (input.Version is null || !settings.RowVersion.AsSpan().SequenceEqual(input.Version))
        {
            return Result.Failure<SiteSettingsInput>(ContentErrors.SiteSettingsConflict);
        }
        else
        {
            settings.Apply(values.Value);
        }

        var entry = db.Entry(settings);
        if (entry.State == EntityState.Unchanged)
        {
            return Result.Success(ToInput(settings));
        }

        // Which fields, never their values: they are contact data.
        var changed = entry.State == EntityState.Added
            ? "*"
            : string.Join(',', entry.Properties.Where(p => p.IsModified).Select(p => p.Metadata.Name));
        audit.Record(new AuditEntry(
            "SiteSettings.Updated",
            nameof(SiteSettings),
            settings.Id,
            new Dictionary<string, string> { ["fields"] = changed }));

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        Guid[] images = settings.LogoMediaId is { } shown ? [shown] : [];
        if (!await mediaUsage.SetAsync(nameof(SiteSettings), settings.Id, images, ct))
        {
            // Deleted since that was checked.
            return LogoNotFound();
        }

        cache.Publish(CacheTags.Pages);
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure<SiteSettingsInput>(ContentErrors.SiteSettingsConflict);
        }

        return Result.Success(ToInput(settings));
    }

    private static Result<SiteSettingsInput> LogoNotFound() =>
        Result.Failure<SiteSettingsInput>(ContentErrors.LogoNotFound with
        {
            Details = new Dictionary<string, string> { [ErrorField] = nameof(SiteSettingsInput.LogoMediaId) },
        });

    private static SiteSettingsInput ToInput(SiteSettings settings) => new()
    {
        BusinessName = settings.BusinessName,
        Tagline = settings.Tagline,
        LogoMediaId = settings.LogoMediaId,
        Phone = settings.Phone,
        Mobile = settings.Mobile,
        Email = settings.Email,
        Address = settings.Address,
        SocialLinks = SiteSettingsJson.SocialLinks(settings.SocialLinksJson)
            .ToDictionary(link => link.Network, string? (link) => link.Url),
        DefaultSeoTitle = settings.DefaultSeoTitle,
        DefaultSeoDescription = settings.DefaultSeoDescription,
        PrimaryColor = SiteSettingsJson.PrimaryColor(settings.ThemeTokensJson),
        NotificationEmail = settings.NotificationEmail,
        NotificationMobile = settings.NotificationMobile,
        NotificationMobile2 = settings.NotificationMobile2,
        NotificationMobile3 = settings.NotificationMobile3,
        Version = settings.RowVersion,
    };
}
