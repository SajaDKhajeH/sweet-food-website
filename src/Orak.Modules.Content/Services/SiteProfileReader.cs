using Microsoft.EntityFrameworkCore;
using Orak.Modules.Content.Domain;
using Orak.Modules.Media.Services;
using Orak.Persistence;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Content.Services;

internal sealed class SiteProfileReader(
    OrakDbContext db, ITenantContext tenantContext, IMediaReader media, TimeProvider clock) : ISiteProfileReader
{
    public async Task<SiteProfile> GetAsync(CancellationToken ct)
    {
        var settings = await db.Set<SiteSettings>().AsNoTracking().SingleOrDefaultAsync(ct);

        if (settings is null)
        {
            return new SiteProfile(tenantContext.Tenant!.Name);
        }

        var links = SiteSettingsJson.SocialLinks(settings.SocialLinksJson);
        var ids = links.Select(l => l.IconMediaId).Append(settings.LogoMediaId).OfType<Guid>().Distinct().ToList();
        var images = ids.Count == 0 ? new Dictionary<Guid, MediaImage>() : await media.FindAsync(ids, ct);
        return new SiteProfile(
            settings.BusinessName,
            settings.Tagline,
            settings.Phone,
            settings.Mobile,
            settings.Email,
            settings.Address,
            // Without its image a network shows its own logo.
            [.. links.Select(l => l.IconMediaId is { } icon && !images.ContainsKey(icon) ? l with { IconMediaId = null } : l)],
            SiteSettingsJson.PrimaryColor(settings.ThemeTokensJson),
            settings.LogoMediaId is { } logo ? images.GetValueOrDefault(logo) : null,
            settings.DefaultSeoTitle,
            settings.DefaultSeoDescription,
            settings.AnnouncementText is { } text && !(settings.AnnouncementEndsAt <= clock.GetUtcNow())
                ? new Announcement(text, settings.AnnouncementLink, settings.AnnouncementEndsAt)
                : null);
    }
}
