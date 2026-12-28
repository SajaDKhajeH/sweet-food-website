using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public.Pages.Shop;

/// <summary>
/// The way from a product to the form of its buyer, who has to sign in for it. Whoever has not bought it is told so.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReviewEntryModel(ReviewReader reader, ReviewForm form, LoginCodeDelivery logins, CurrentBuyer currentBuyer) : PageModel
{
    public string Slug { get; private set; } = string.Empty;

    public string ProductName { get; private set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync(string slug, CancellationToken ct)
    {
        if (await reader.FindProductNameAsync(slug, ct) is not { } name || !await reader.AreOfferedAsync(ct) || !await logins.WorksAsync(ct))
        {
            return NotFound();
        }

        if (await currentBuyer.GetAsync(ct) is not { } buyer)
        {
            return Redirect(AccountAddress.LoginFor(checkout: false, slug));
        }

        if (await form.FindLineAsync(slug, buyer, ct) is var (accessToken, lineNumber))
        {
            return Redirect(ShopAddress.OrderReview(accessToken, lineNumber));
        }

        (Slug, ProductName) = (slug, name);
        return Page();
    }
}
