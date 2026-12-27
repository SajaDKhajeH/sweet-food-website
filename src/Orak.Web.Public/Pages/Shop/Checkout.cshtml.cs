using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Payments;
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
    DiscountReader discounts,
    IServiceProvider services) : PageModel
{
    // Internal, so they cannot be parameters of this public constructor.
    private readonly FormTokens _tokens = services.GetRequiredService<FormTokens>();
    private readonly CodeCookie _codes = services.GetRequiredService<CodeCookie>();
    private readonly CodeAttempts _attempts = services.GetRequiredService<CodeAttempts>();

    [BindProperty]
    public CheckoutInput Input { get; set; } = new();

    /// <summary>Not a part of the order: the next try may be another one.</summary>
    [BindProperty]
    public OnlinePaymentMethod PaymentMethod { get; set; } = OnlinePaymentMethod.Card;

    /// <summary>What the buyer can pay with.</summary>
    public IReadOnlyList<OnlinePaymentMethod> PaymentMethods { get; private set; } = [];

    public CheckoutQuote Quote { get; private set; } = null!;

    public string Token { get; private set; } = string.Empty;

    /// <summary>The form was open for too long and has to be sent again.</summary>
    public bool IsExpired { get; private set; }

    /// <summary>The buyer sees other prices than before.</summary>
    public bool IsPriceChanged { get; private set; }

    /// <summary>The button to pay was pressed with a code in the field: the buyer sees the new price first.</summary>
    public bool IsCodeNew { get; private set; }

    /// <summary>The code was taken away, because this buyer cannot use it.</summary>
    public CodeProblem CodeProblem { get; private set; }

    /// <summary>Null while the shop has no code that somebody could type.</summary>
    internal TypedCode? Code { get; private set; }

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

    public async Task<IActionResult> OnPostAsync(string? token, string? seen, string? code, CancellationToken ct)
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

        if (!string.IsNullOrWhiteSpace(code))
        {
            Token = token;
            IsCodeNew = true;
            return await ShowAsync(cart, ct, code);
        }

        var outcome = await checkout.PlaceAsync(checkoutId, cart, _codes.Read(Request), seen, Input, await currentBuyer.GetAsync(ct), ct);
        if (outcome.AccessToken is { } accessToken)
        {
            CartCookie.Write(Response, ShopCart.Parse(null));
            _codes.Write(Response, null);
            await pageCache.ForgetCurrentAsync(HttpContext);

            // The order stays when the gateway does not answer; its page offers to pay again.
            return Redirect(await payments.StartAsync(accessToken, PaymentMethod, Request.PaymentReturn(), ct) is { } paymentPage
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
        CodeProblem = outcome.CodeProblem;
        return await ShowAsync(cart, ct);
    }

    /// <summary>Puts a code on the order or takes it away; what else is typed in the form stays there.</summary>
    public async Task<IActionResult> OnPostCodeAsync(string? token, string? code, bool dropCode, CancellationToken ct)
    {
        if (!await carts.IsOrderingEnabledAsync(ct))
        {
            return NotFound();
        }

        Token = _tokens.Read(FormTokens.Checkout, token) is null ? _tokens.Create(FormTokens.Checkout) : token!;
        return await ShowAsync(CartCookie.Read(Request), ct, dropCode ? string.Empty : code);
    }

    /// <param name="cart">What to buy.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <param name="typed">A code that is to take the place of the one the cart has; empty for none.</param>
    private async Task<IActionResult> ShowAsync(ShopCart cart, CancellationToken ct, string? typed = null)
    {
        var isTooOften = !string.IsNullOrWhiteSpace(typed) && !_attempts.Take(HttpContext);
        var kept = _codes.Read(Request);
        var code = isTooOften || CodeProblem != CodeProblem.None ? null : typed ?? kept;
        if (await checkout.QuoteAsync(cart, code, await currentBuyer.GetAsync(ct), ct) is not { } quote)
        {
            return Redirect(ShopAddress.Cart);
        }

        Quote = quote;
        PaymentMethods = await payments.ListMethodsAsync(ct);
        if (quote.Price.Code is null && kept is not null && !isTooOften)
        {
            _codes.Write(Response, null);
        }

        _codes.Keep(HttpContext, quote.Price.Code);
        IsCodeNew = IsCodeNew && quote.Price.Code is { CanStillCount: true };
        var said = CodeProblem == CodeProblem.None ? quote.Price.Code : new CartCode(kept ?? string.Empty, CodeProblem);
        Code = said is not null || isTooOften || await discounts.HasCodesAsync(ct)
            ? new TypedCode(said, isTooOften, typed, ShopAddress.CheckoutCode)
            : null;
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
