using Microsoft.AspNetCore.Mvc.RazorPages;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Tenancy;

namespace Orak.Web.Public.Pages;

public sealed class IndexModel(ITenantContext tenantContext, ShopCatalogReader catalog) : PageModel
{
    /// <summary>Null for another vertical, and for a shop that has nothing to show yet.</summary>
    public ShopHome? Shop { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        if (tenantContext.Tenant?.Vertical == Vertical.Shop
            && await catalog.GetHomeAsync(ct) is { Newest.Count: > 0 } shop)
        {
            Shop = shop;
        }
    }
}
