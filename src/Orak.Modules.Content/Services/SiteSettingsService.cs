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

    /// <summary>The <see cref="ErrorField"/> of the icon of a network.</summary>
    public static string IconField(SocialNetwork network) => SiteSettingsJson.IconKey(network);

    /// <summary>Shown in the form while the owner has not chosen a colour.</summary>
    public string DefaultPrimaryColor => ThemeColor.DefaultFor(tenantContext.Tenant?.Vertical);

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

        var values = SiteSettingsValidator.Validate(input, DefaultPrimaryColor);
        if (!values.IsSuccess)
        {
            return Result.Failure<SiteSettingsInput>(values.Error!);
        }

        if (await FindMissingImageAsync(values.Value, ct) is { } missing)
        {
            return Result.Failure<SiteSettingsInput>(missing);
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
        if (!await mediaUsage.SetAsync(nameof(SiteSettings), settings.Id, Images(values.Value).Select(i => i.Id).Distinct(), ct))
        {
            // Deleted since that was checked.
            return Result.Failure<SiteSettingsInput>(
                await FindMissingImageAsync(values.Value, ct) ?? ContentErrors.SiteSettingsConflict);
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

    /// <returns>The problem with the first image that the tenant does not have.</returns>
    private async Task<Error?> FindMissingImageAsync(SiteSettingsValues values, CancellationToken ct)
    {
        var images = Images(values).ToList();
        if (images.Count == 0)
        {
            return null;
        }

        var found = await media.FindAsync([.. images.Select(i => i.Id).Distinct()], ct);
        return images.Find(i => !found.ContainsKey(i.Id)) is { Field: { } field }
            ? (field == nameof(SiteSettingsInput.LogoMediaId) ? ContentErrors.LogoNotFound : ContentErrors.SocialIconNotFound) with
            {
                Details = new Dictionary<string, string> { [ErrorField] = field },
            }
            : null;
    }

    private static IEnumerable<(string Field, Guid Id)> Images(SiteSettingsValues values)
    {
        if (values.LogoMediaId is { } logo)
        {
            yield return (nameof(SiteSettingsInput.LogoMediaId), logo);
        }

        foreach (var link in SiteSettingsJson.SocialLinks(values.SocialLinksJson))
        {
            if (link.IconMediaId is { } icon)
            {
                yield return (IconField(link.Network), icon);
            }
        }
    }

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
        SocialIcons = SiteSettingsJson.SocialLinks(settings.SocialLinksJson)
            .ToDictionary(link => link.Network, link => link.IconMediaId),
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
