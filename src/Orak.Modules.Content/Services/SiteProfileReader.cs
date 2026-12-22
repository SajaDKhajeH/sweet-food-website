using Microsoft.EntityFrameworkCore;
using Orak.Modules.Content.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Content.Services;

internal sealed class SiteProfileReader(OrakDbContext db, ITenantContext tenantContext) : ISiteProfileReader
{
    public async Task<SiteProfile> GetAsync(CancellationToken ct)
    {
        var settings = await db.Set<SiteSettings>().AsNoTracking().SingleOrDefaultAsync(ct);

        return settings is null
            ? new SiteProfile(tenantContext.Tenant!.Name)
            : new SiteProfile(
                settings.BusinessName,
                settings.Tagline,
                settings.Phone,
                settings.Mobile,
                settings.Email,
                settings.Address,
                SiteSettingsJson.SocialLinks(settings.SocialLinksJson),
                SiteSettingsJson.PrimaryColor(settings.ThemeTokensJson));
    }
}
