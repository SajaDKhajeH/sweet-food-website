using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public.Pages.Shop;

[OutputCache(PolicyName = PageCachePolicy.List)]
public sealed class IndexModel(ShopCatalogReader catalog) : PageModel
{
    internal ProductListModel List { get; private set; } = null!;

    // "page" is also a route value of Razor Pages, so the source is named.
    public async Task<IActionResult> OnGetAsync(
        [FromQuery(Name = ProductListQuery.PageName)] int page = 1, CancellationToken ct = default)
    {
        var query = ProductListQuery.From(Request.Query);
        var category = query.Category is null ? null : await catalog.FindCategoryAsync(query.Category, ct);
        if (!ModelState.IsValid || (query.Category is not null && category is null))
        {
            return NotFound();
        }

        var products = await catalog.ListProductsAsync(query.ToFilter(category?.Id), query.Sort ?? ShopProductSort.Newest, page, ct);
        if (!ProductListModel.Exists(page, products))
        {
            return NotFound();
        }

        List = new ProductListModel(ShopAddress.All, query, page, products, await catalog.ListOptionsAsync(null, ct))
        {
            Categories = await catalog.ListCategoriesAsync(ct),
        };
        return Page();
    }
}
