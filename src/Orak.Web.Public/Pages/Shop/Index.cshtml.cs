using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public.Pages.Shop;

public sealed class IndexModel(ShopCatalogReader catalog) : PageModel
{
    internal ProductListModel List { get; private set; } = null!;

    internal IReadOnlyList<ShopCategoryCard> Categories { get; private set; } = [];

    // "page" is also a route value of Razor Pages, so the source is named.
    public async Task<IActionResult> OnGetAsync(
        [FromQuery(Name = "sort")] string? sortName, [FromQuery(Name = "page")] int page = 1, CancellationToken ct = default)
    {
        var sort = ShopAddress.Sort(sortName);
        var products = await catalog.ListProductsAsync(null, sort ?? ShopProductSort.Newest, page, ct);
        if (!ModelState.IsValid || !ProductListModel.Exists(page, products))
        {
            return NotFound();
        }

        List = new ProductListModel(ShopAddress.All, sort, page, products);
        Categories = await catalog.ListCategoriesAsync(ct);
        return Page();
    }
}
