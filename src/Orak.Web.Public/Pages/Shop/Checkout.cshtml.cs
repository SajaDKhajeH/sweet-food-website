using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;

namespace Orak.Web.Public.Pages.Shop;

[IgnoreAntiforgeryToken]
[SameOrigin]
[EnableRateLimiting(PublicRateLimit.Checkout)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CheckoutModel(
    CheckoutService checkout,
    ShopCartReader carts,
    PaymentService payments,
    PageCache pageCache,
    CurrentBuyer currentBuyer,
    BuyerAddressService addresses,
    LoginCodeDelivery loginCodes,
    IServiceProvider services) : PageModel
{
    // Internal, so it cannot be a parameter of this public constructor.
    private readonly FormTokens _tokens = services.GetRequiredService<FormTokens>();

    [BindProperty]
    public CheckoutInput Input { get; set; } = new();

    public CheckoutQuote Quote { get; private set; } = null!;

    public string Token { get; private set; } = string.Empty;

    /// <summary>The form was open for too long and has to be sent again.</summary>
    public bool IsExpired { get; private set; }

    /// <summary>The buyer sees other prices than before.</summary>
    public bool IsPriceChanged { get; private set; }

    public IReadOnlyDictionary<string, Error> Errors { get; private set; } = new Dictionary<string, Error>();

    /// <summary>Of the buyer who is signed in.</summary>
    public IReadOnlyList<SavedAddress> Addresses { get; private set; } = [];

    /// <summary>The typed address can be kept for the next order.</summary>
    public bool CanSaveAddress { get; private set; }

    /// <summary>A guest is told that signing in saves typing; buying without it stays possible.</summary>
    public bool OffersLogin { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (!await carts.IsOrderingEnabledAsync(ct))
        {
            return NotFound();
        }

        Token = _tokens.Create(FormTokens.Checkout);
        if (await currentBuyer.GetAsync(ct) is { } buyer)
        {
            Input.AddressId = (await addresses.ListAsync(buyer, ct)).FirstOrDefault()?.Id;
            Input.Mobile = buyer.Mobile;
            Input.SaveAddress = true;
        }

        return await ShowAsync(CartCookie.Read(Request), ct);
    }

    public async Task<IActionResult> OnPostAsync(string? token, string? seen, CancellationToken ct)
    {
        if (!await carts.IsOrderingEnabledAsync(ct))
        {
            return NotFound();
        }

        var cart = CartCookie.Read(Request);
        if (token is null || _tokens.Read(FormTokens.Checkout, token) is not { } checkoutId)
        {
            Token = _tokens.Create(FormTokens.Checkout);
            IsExpired = true;
            return await ShowAsync(cart, ct);
        }

        var outcome = await checkout.PlaceAsync(checkoutId, cart, seen, Input, await currentBuyer.GetAsync(ct), ct);
        if (outcome.AccessToken is { } accessToken)
        {
            CartCookie.Write(Response, ShopCart.Parse(null));
            await pageCache.ForgetCurrentAsync(HttpContext);

            // The order stays when the gateway does not answer; its page offers to pay again.
            return Redirect(await payments.StartAsync(accessToken, Request.PaymentReturn(), ct) is { } paymentPage
                ? paymentPage.AbsoluteUri
                : ShopAddress.Order(accessToken, PaymentNotice.Unavailable));
        }

        if (outcome.IsCartChanged)
        {
            return Redirect(ShopAddress.Cart);
        }

        Token = token;
        IsPriceChanged = outcome.IsPriceChanged;
        Errors = outcome.Errors ?? Errors;
        return await ShowAsync(cart, ct);
    }

    private async Task<IActionResult> ShowAsync(ShopCart cart, CancellationToken ct)
    {
        if (await checkout.QuoteAsync(cart, ct) is not { } quote)
        {
            return Redirect(ShopAddress.Cart);
        }

        Quote = quote;
        if (quote.ShippingMethods is [var only])
        {
            Input.ShippingMethodId ??= only.Id;
        }

        if (await currentBuyer.GetAsync(ct) is { } buyer)
        {
            Addresses = await addresses.ListAsync(buyer, ct);
            CanSaveAddress = Addresses.Count < BuyerAddressService.MaxCount;
        }
        else
        {
            OffersLogin = await loginCodes.WorksAsync(ct);
        }

        // One that is gone cannot be chosen, so the fields to type show again.
        if (Addresses.All(a => a.Id != Input.AddressId))
        {
            Input.AddressId = null;
        }

        return Page();
    }
}
