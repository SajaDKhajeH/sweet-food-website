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

        var logo = settings.LogoMediaId is { } id ? (await media.FindAsync([id], ct)).GetValueOrDefault(id) : null;
        return new SiteProfile(
            settings.BusinessName,
            settings.Tagline,
            settings.Phone,
            settings.Mobile,
            settings.Email,
            settings.Address,
            SiteSettingsJson.SocialLinks(settings.SocialLinksJson),
            SiteSettingsJson.PrimaryColor(settings.ThemeTokensJson),
            logo,
            settings.DefaultSeoTitle,
            settings.DefaultSeoDescription,
            settings.AnnouncementText is { } text && !(settings.AnnouncementEndsAt <= clock.GetUtcNow())
                ? new Announcement(text, settings.AnnouncementLink, settings.AnnouncementEndsAt)
                : null);
    }
}
