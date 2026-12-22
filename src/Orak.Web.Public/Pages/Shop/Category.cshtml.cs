using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public.Pages.Shop;

public sealed class CategoryModel(ShopCatalogReader catalog) : PageModel
{
    public ShopCategoryDetails Category { get; private set; } = null!;

    internal ProductListModel List { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(
        string slug,
        [FromQuery(Name = "sort")] string? sortName,
        [FromQuery(Name = "page")] int page = 1,
        CancellationToken ct = default)
    {
        if (!ModelState.IsValid || await catalog.FindCategoryAsync(slug, ct) is not { } category)
        {
            return NotFound();
        }

        var sort = ShopAddress.Sort(sortName);
        var products = await catalog.ListProductsAsync(category.Id, sort ?? ShopProductSort.Arranged, page, ct);
        if (!ProductListModel.Exists(page, products))
        {
            return NotFound();
        }

        Category = category;
        List = new ProductListModel(ShopAddress.Category(category.Slug), sort, page, products);
        return Page();
    }
}
