using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public.Pages.Shop.Account;

[IgnoreAntiforgeryToken]
[SameOrigin]
[EnableRateLimiting(PublicRateLimit.Account)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OrdersModel(CurrentBuyer currentBuyer, OrderReader orders, BuyerSessions sessions) : BuyerPageModel(currentBuyer)
{
    /// <summary>So few are seen at once.</summary>
    public const int CountWithoutFilter = 3;

    public BuyerOrderPage Orders { get; private set; } = null!;

    // The value is named like the method of the framework.
    public async Task<IActionResult> OnGetAsync(
        [FromQuery(Name = "page")] int? number, [FromQuery(Name = AccountAddress.FilterName)] string? filter, CancellationToken ct)
    {
        if (await orders.ListAsync(Buyer, AccountAddress.Filter(filter), number ?? 1, ct) is not { } page)
        {
            return NotFound();
        }

        Orders = page;
        return Page();
    }

    public async Task<IActionResult> OnPostLogoutAsync(CancellationToken ct)
    {
        await sessions.EndAsync(BuyerCookies.Read(Request, BuyerCookies.Session), ct);
        return Leave();
    }

    public async Task<IActionResult> OnPostLogoutAllAsync(CancellationToken ct)
    {
        await sessions.EndAllAsync(Buyer, ct);
        return Leave();
    }

    private RedirectResult Leave()
    {
        BuyerCookies.Delete(Response, BuyerCookies.Session);
        BuyerCookies.Delete(Response, BuyerCookies.Login);
        FavoriteCookies.ForgetCount(Response);
        return Redirect("/");
    }
}
