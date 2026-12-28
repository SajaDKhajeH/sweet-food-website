using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public.Pages.Shop;

/// <summary>All published reviews of a product (SHOP.md §13).</summary>
[OutputCache(PolicyName = PageCachePolicy.Reviews)]
public sealed class ReviewsModel(ReviewReader reader) : PageModel
{
    public string Slug { get; private set; } = string.Empty;

    public string ProductName { get; private set; } = string.Empty;

    public ReviewSummary Summary { get; private set; } = ReviewSummary.None;

    public IReadOnlyList<ShownReview> Reviews { get; private set; } = [];

    /// <summary>Only those with so many; null for all.</summary>
    public int? Stars { get; private set; }

    /// <summary>Counted from 1.</summary>
    public int Number { get; private set; }

    public int PageCount { get; private set; }

    public async Task<IActionResult> OnGetAsync(
        string slug,
        [FromQuery(Name = ShopAddress.StarsName)] int? stars,
        [FromQuery(Name = ShopAddress.PageName)] int number = 1,
        CancellationToken ct = default)
    {
        if (!ModelState.IsValid
            || stars is < 1 or > ReviewInput.MaxRating
            || await reader.FindProductNameAsync(slug, ct) is not { } name)
        {
            return NotFound();
        }

        Summary = await reader.SummarizeAsync(slug, ct);
        if (Summary.Count == 0)
        {
            // The last one was taken away, or the shop does not show them any more.
            return Redirect(ShopAddress.Product(slug));
        }

        PageCount = Math.Max(1, (Summary.CountOf(stars) + ReviewReader.PageSize - 1) / ReviewReader.PageSize);
        if (number < 1 || number > PageCount)
        {
            return NotFound();
        }

        (Slug, ProductName, Stars, Number) = (slug, name, stars, number);
        Reviews = await reader.ListAsync(slug, stars, number, ReviewReader.PageSize, ct);
        return Page();
    }
}
