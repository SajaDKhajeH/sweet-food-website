using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Orak.Modules.Shop.Services;
using Orak.Modules.Studio.Services;
using Orak.SharedKernel.Tenancy;

namespace Orak.Web.Public.Pages;

[OutputCache(PolicyName = PageCachePolicy.Plain)]
public sealed class IndexModel(ITenantContext tenantContext, ShopCatalogReader catalog, StudioSiteReader studios) : PageModel
{
    /// <summary>Null for another vertical, and for a shop that has nothing to show yet.</summary>
    public ShopHome? Shop { get; private set; }

    /// <summary>The same for a studio.</summary>
    public StudioHome? Studio { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        if (tenantContext.Tenant?.Vertical == Vertical.Shop)
        {
            Shop = await catalog.GetHomeAsync(ct);
        }
        else if (tenantContext.Tenant?.Vertical == Vertical.Studio)
        {
            Studio = await studios.GetHomeAsync(ct);
        }
    }
}
