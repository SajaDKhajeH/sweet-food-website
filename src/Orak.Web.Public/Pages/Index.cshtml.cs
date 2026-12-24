using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Orak.Modules.Shop.Services;
using Orak.Modules.Studio.Services;
using Orak.SharedKernel.Verticals;

namespace Orak.Web.Public.Pages;

[OutputCache(PolicyName = PageCachePolicy.Plain)]
public sealed class IndexModel(TenantModules modules, ShopCatalogReader catalog, StudioSiteReader studios) : PageModel
{
    /// <summary>Null for another vertical, and for a shop that has nothing to show yet.</summary>
    public ShopHome? Shop { get; private set; }

    /// <summary>The same for a studio.</summary>
    public StudioHome? Studio { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        if (modules.Has(VerticalModule.Shop))
        {
            Shop = await catalog.GetHomeAsync(ct);
        }
        else if (modules.Has(VerticalModule.Studio))
        {
            Studio = await studios.GetHomeAsync(ct);
        }
    }
}
