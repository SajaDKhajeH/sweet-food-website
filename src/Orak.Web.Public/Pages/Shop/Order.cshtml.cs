using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public.Pages.Shop;

/// <summary>For whoever has the link, signed in or not (SHOP.md §5).</summary>
[IgnoreAntiforgeryToken]
[SameOrigin]
[EnableRateLimiting(PublicRateLimit.Checkout)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OrderModel(
    OrderReader orders, PaymentService payments, OrderMessages messages, CurrentBuyer currentBuyer, LoginCodeDelivery loginCodes) : PageModel
{
    public OrderDetails Order { get; private set; } = null!;

    public string AccessToken { get; private set; } = string.Empty;

    /// <summary>From the address, so it is shown only while it can be true.</summary>
    public PaymentNotice Notice { get; private set; }

    /// <summary>The address of this page comes by SMS as well.</summary>
    public bool HasMessage => messages.ReachesBuyer;

    /// <summary>The buyer can find this order by signing in with its number.</summary>
    public bool IsInAccount { get; private set; }

    public bool IsSignedIn { get; private set; }

    public async Task<IActionResult> OnPostPayAsync(string accessToken, CancellationToken ct) =>
        Redirect(await payments.StartAsync(accessToken, Request.PaymentReturn(), ct) is { } paymentPage
            ? paymentPage.AbsoluteUri
            : ShopAddress.Order(accessToken, PaymentNotice.Unavailable));

    public async Task<IActionResult> OnGetAsync(string accessToken, PaymentNotice payment, CancellationToken ct)
    {
        if (await orders.FindAsync(accessToken, ct) is not { } order)
        {
            return NotFound();
        }

        // The address is the key to the order, so only the host is ever told. Not "no-referrer": with that, browsers send
        // the forms of the page with "Origin: null".
        Response.Headers["Referrer-Policy"] = "strict-origin";
        Order = order;
        IsInAccount = await loginCodes.WorksAsync(ct);
        IsSignedIn = await currentBuyer.GetAsync(ct) is not null;
        AccessToken = accessToken;
        Notice = order.Status == OrderStatus.PendingPayment ? payment : PaymentNotice.None;
        return Page();
    }
}
