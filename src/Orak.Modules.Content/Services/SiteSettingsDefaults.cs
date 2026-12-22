using Orak.Modules.Content.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Provisioning;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Content.Services;

internal sealed class SiteSettingsDefaults(OrakDbContext db) : ITenantDefaults
{
    public void Add(string businessName, string ownerMobile)
    {
        MobileNumber.TryNormalize(ownerMobile, out var mobile);
        db.Add(SiteSettings.Create(new SiteSettingsValues(
            businessName,
            Tagline: null,
            Phone: null,
            Mobile: null,
            Email: null,
            Address: null,
            SiteSettings.EmptyJson,
            DefaultSeoTitle: null,
            DefaultSeoDescription: null,
            SiteSettings.EmptyJson,
            NotificationEmail: null,
            NotificationMobile: mobile)));
    }
}
