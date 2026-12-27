using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public.Pages.Shop;

/// <summary>For whoever has the link, signed in or not (SHOP.md §5).</summary>
[IgnoreAntiforgeryToken]
[SameOrigin]
[EnableRateLimiting(PublicRateLimit.Checkout)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OrderModel(
    OrderReader orders,
    PaymentService payments,
    OrderMessages messages,
    CurrentBuyer currentBuyer,
    LoginCodeDelivery loginCodes,
    StorePageReader pages) : PageModel
{
    public BuyerOrder Order { get; private set; } = null!;

    public string AccessToken { get; private set; } = string.Empty;

    /// <summary>From the address, so it is shown only while it can be true.</summary>
    public PaymentNotice Notice { get; private set; }

    /// <summary>What the buyer can pay with, while there is something to pay.</summary>
    public IReadOnlyList<OnlinePaymentMethod> PaymentMethods { get; private set; } = [];

    /// <summary>The address of this page comes by SMS as well.</summary>
    public bool HasMessage => messages.ReachesBuyer;

    /// <summary>The buyer can find this order by signing in with its number.</summary>
    public bool IsInAccount { get; private set; }

    public bool IsSignedIn { get; private set; }

    /// <summary>The page about giving goods back, as soon as the buyer has them.</summary>
    public StorePageLink? Returns { get; private set; }

    public async Task<IActionResult> OnPostPayAsync(
        string accessToken, CancellationToken ct, OnlinePaymentMethod paymentMethod = OnlinePaymentMethod.Card) =>
        Redirect(await payments.StartAsync(accessToken, paymentMethod, Request.PaymentReturn(), ct) is { } paymentPage
            ? paymentPage.AbsoluteUri
            : ShopAddress.Order(accessToken, PaymentNotice.Unavailable));

    public async Task<IActionResult> OnGetAsync(string accessToken, PaymentNotice payment, CancellationToken ct)
    {
        var buyer = await currentBuyer.GetAsync(ct);
        if (await orders.FindAsync(accessToken, buyer, ct) is not { } order)
        {
            return NotFound();
        }

        // The address is the key to the order, so only the host is ever told. Not "no-referrer": with that, browsers send
        // the forms of the page with "Origin: null".
        Response.Headers["Referrer-Policy"] = "strict-origin";
        Order = order;
        IsInAccount = await loginCodes.WorksAsync(ct);
        IsSignedIn = buyer is not null;
        AccessToken = accessToken;
        Returns = order.State.Status == OrderStatus.Delivered ? await pages.FindReturnsAsync(ct) : null;
        PaymentMethods = order.Details.CanBePaid || order.State.RestDueToman > 0 ? await payments.ListMethodsAsync(ct) : [];
        Notice = order.State is { Status: OrderStatus.PendingPayment } or { RestDueToman: > 0 } ? payment : PaymentNotice.None;
        return Page();
    }
}
