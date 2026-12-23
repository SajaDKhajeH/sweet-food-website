using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public.Pages.Shop;

[OutputCache(PolicyName = PageCachePolicy.List)]
public sealed class CategoryModel(ShopCatalogReader catalog) : PageModel
{
    public ShopCategoryDetails Category { get; private set; } = null!;

    internal ProductListModel List { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(
        string slug, [FromQuery(Name = ProductListQuery.PageName)] int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || await catalog.FindCategoryAsync(slug, ct) is not { } category)
        {
            return NotFound();
        }

        // The category is the page itself here.
        var query = ProductListQuery.From(Request.Query) with { Category = null };
        var products = await catalog.ListProductsAsync(query.ToFilter(category.Id), query.Sort ?? ShopProductSort.Arranged, page, ct);
        if (!ProductListModel.Exists(page, products))
        {
            return NotFound();
        }

        Category = category;
        List = new ProductListModel(
            ShopAddress.Category(category.Slug), query, page, products, await catalog.ListOptionsAsync(category.Id, ct))
        {
            IsArranged = true,
        };
        return Page();
    }
}
