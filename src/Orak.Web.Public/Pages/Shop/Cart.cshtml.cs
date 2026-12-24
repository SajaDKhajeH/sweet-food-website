using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public.Pages.Shop;

[IgnoreAntiforgeryToken]
[SameOrigin]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CartModel(
    ShopCartReader reader, CartPricer pricer, DiscountReader discounts, CurrentBuyer currentBuyer, IServiceProvider services) : PageModel
{
    // Internal, so they cannot be parameters of this public constructor.
    private readonly CodeCookie _codes = services.GetRequiredService<CodeCookie>();
    private readonly CodeAttempts _attempts = services.GetRequiredService<CodeAttempts>();

    public IReadOnlyList<ShopCartLine> Lines { get; private set; } = [];

    /// <summary>Something in the cart is not for sale any more and was taken out.</summary>
    public bool HasLostLines { get; private set; }

    /// <summary>The last product was not added, because the cart has no room.</summary>
    public bool IsFull { get; private set; }

    /// <summary>What the buyer typed and nobody can read as a quantity, by variant.</summary>
    public IReadOnlyDictionary<Guid, string> Unreadable { get; private set; } = new Dictionary<Guid, string>();

    public bool HasProblem => Unreadable.Count > 0 || Lines.Any(l => l.Problem != SaleQuantityProblem.None);

    /// <summary>Of the lines that can be bought as they are.</summary>
    public CartPrice Price { get; private set; } = new([]);

    /// <summary>Null while the shop has no code that somebody could type.</summary>
    internal TypedCode? Code { get; private set; }

    /// <summary>The line that has just been added.</summary>
    public ShopCartLine? Added { get; private set; }

    /// <summary>The lowest price of the shipping; null when there is none to tell.</summary>
    public decimal? ShippingToman { get; private set; }

    /// <summary>The way to send this cart free that needs the least more; null when there is no such offer.</summary>
    public CheckoutShipping? FreeShipping { get; private set; }

    /// <summary>What is missing for <see cref="FreeShipping"/>; zero when the cart has enough.</summary>
    public decimal FreeShippingMissingToman => Math.Max(0, FreeShipping?.FreeFromToman - Price.GoodsToman ?? 0);

    public async Task<IActionResult> OnGetAsync(Guid? added, CancellationToken ct)
    {
        var page = await ShowAsync(CartCookie.Read(Request), ct);
        Added = Lines.FirstOrDefault(l => l.VariantId == added);
        return page;
    }

    /// <summary>From the product page. More of a variant that is in the cart already is added to it.</summary>
    public async Task<IActionResult> OnPostAddAsync(Guid variant, string? quantity, CancellationToken ct)
    {
        var added = ShopCart.Parse(null);
        var isNumber = SaleQuantity.TryParse(quantity, out var wanted);
        added.TrySet(variant, isNumber && wanted > 0 ? wanted : 1);
        if (!await reader.IsOrderingEnabledAsync(ct) || await reader.ListAsync(added, ct) is not [var line])
        {
            return NotFound();
        }

        // The product page checks the quantity again and says what is wrong with it.
        if (!isNumber || wanted == 0 || line.Problem != SaleQuantityProblem.None)
        {
            return Redirect(ShopAddress.Quantity(line.ProductSlug, variant, line.SizeName is not null, quantity));
        }

        var cart = CartCookie.Read(Request);
        if (!cart.TrySet(variant, Math.Min(cart.QuantityOf(variant) + wanted, SaleQuantity.Max)))
        {
            IsFull = true;
            return await ShowAsync(cart, ct);
        }

        CartCookie.Write(Response, cart);
        return Redirect(ShopAddress.Added(variant));
    }

    /// <summary>All quantities at once. One that breaks a rule is kept, and the page says what is wrong with it.</summary>
    /// <param name="quantities">As typed, by variant. Null when the form has none, as with lines that are sold out.</param>
    /// <param name="code">A discount code, as typed; empty for the one the cart has.</param>
    /// <param name="dropCode">Takes the code of the cart away.</param>
    /// <param name="checkout">The buyer wants to go on to the checkout, which sends a cart that cannot be bought back.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<IActionResult> OnPostUpdateAsync(
        Dictionary<Guid, string?>? quantities, string? code, bool dropCode, bool checkout, CancellationToken ct)
    {
        if (!await reader.IsOrderingEnabledAsync(ct))
        {
            return NotFound();
        }

        var cart = CartCookie.Read(Request);
        var unreadable = new Dictionary<Guid, string>();
        foreach (var (variant, text) in (quantities ?? []).Where(q => cart.QuantityOf(q.Key) > 0))
        {
            if (!SaleQuantity.TryParse(text, out var quantity) || !cart.TrySet(variant, quantity))
            {
                unreadable[variant] = text ?? string.Empty;
            }
        }

        CartCookie.Write(Response, cart);
        Unreadable = unreadable;
        if (dropCode)
        {
            _codes.Write(Response, null);
        }
        else if (!string.IsNullOrWhiteSpace(code))
        {
            var page = await ShowAsync(cart, ct, code);
            if (Code is not { IsTooOften: false, Code.CanStillCount: true })
            {
                return page;
            }
        }

        return unreadable.Count == 0
            ? Redirect(checkout ? ShopAddress.Checkout : ShopAddress.Cart)
            : await ShowAsync(cart, ct);
    }

    public async Task<IActionResult> OnPostRemoveAsync(Guid variant, CancellationToken ct)
    {
        if (!await reader.IsOrderingEnabledAsync(ct))
        {
            return NotFound();
        }

        var cart = CartCookie.Read(Request);
        cart.Remove(variant);
        CartCookie.Write(Response, cart);
        return Redirect(ShopAddress.Cart);
    }

    /// <param name="cart">What is in it.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <param name="typed">A code that is to take the place of the one the cart has.</param>
    private async Task<IActionResult> ShowAsync(ShopCart cart, CancellationToken ct, string? typed = null)
    {
        if (!await reader.IsOrderingEnabledAsync(ct))
        {
            return NotFound();
        }

        Lines = await reader.ListAsync(cart, ct);
        var lost = cart.Entries.Select(e => e.VariantId).Except(Lines.Select(l => l.VariantId)).ToList();
        if (lost.Count > 0)
        {
            lost.ForEach(cart.Remove);
            CartCookie.Write(Response, cart);
            HasLostLines = true;
        }

        if (Lines.Count > 0)
        {
            var isTooOften = typed is not null && !_attempts.Take(HttpContext);
            var code = isTooOften ? null : typed ?? _codes.Read(Request);
            Price = await pricer.PriceAsync(
                [.. Lines.Where(l => l.Problem == SaleQuantityProblem.None && !Unreadable.ContainsKey(l.VariantId))],
                code,
                await currentBuyer.GetAsync(ct),
                ct);
            _codes.Keep(HttpContext, Price.Code);
            Code = Price.Code is not null || isTooOften || await discounts.HasCodesAsync(ct)
                ? new TypedCode(Price.Code, isTooOften, typed)
                : null;
            var shipping = await reader.ListPricedShippingAsync(ct);
            ShippingToman = shipping.Min(m => (decimal?)m.PriceFor(Price.GoodsToman));
            FreeShipping = shipping.Where(m => m.FreeFromToman is not null && m.PriceToman > 0).MinBy(m => m.FreeFromToman);
        }

        return Page();
    }
}
