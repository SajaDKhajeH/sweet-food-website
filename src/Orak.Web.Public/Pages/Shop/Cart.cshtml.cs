using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public.Pages.Shop;

[IgnoreAntiforgeryToken]
[SameOrigin]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CartModel(ShopCartReader reader) : PageModel
{
    public IReadOnlyList<ShopCartLine> Lines { get; private set; } = [];

    /// <summary>Something in the cart is not for sale any more and was taken out.</summary>
    public bool HasLostLines { get; private set; }

    /// <summary>The last product was not added, because the cart has no room.</summary>
    public bool IsFull { get; private set; }

    /// <summary>What the buyer typed and nobody can read as a quantity, by variant.</summary>
    public IReadOnlyDictionary<Guid, string> Unreadable { get; private set; } = new Dictionary<Guid, string>();

    public bool HasProblem => Unreadable.Count > 0 || Lines.Any(l => l.Problem != SaleQuantityProblem.None);

    /// <summary>Of the lines that can be bought as they are.</summary>
    public decimal SubtotalToman =>
        Lines.Where(l => l.Problem == SaleQuantityProblem.None && !Unreadable.ContainsKey(l.VariantId)).Sum(l => l.TotalToman);

    /// <summary>The line that has just been added.</summary>
    public ShopCartLine? Added { get; private set; }

    /// <summary>The lowest price of the shipping; null when there is none to tell.</summary>
    public decimal? ShippingToman { get; private set; }

    /// <summary>The way to send this cart free that needs the least more; null when there is no such offer.</summary>
    public CheckoutShipping? FreeShipping { get; private set; }

    /// <summary>What is missing for <see cref="FreeShipping"/>; zero when the cart has enough.</summary>
    public decimal FreeShippingMissingToman => Math.Max(0, FreeShipping?.FreeFromToman - SubtotalToman ?? 0);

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
            return Redirect(ShopAddress.Quantity(line.ProductSlug, variant, quantity));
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
    /// <param name="quantities">As typed, by variant.</param>
    /// <param name="checkout">The buyer wants to go on to the checkout, which sends a cart that cannot be bought back.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<IActionResult> OnPostUpdateAsync(Dictionary<Guid, string?> quantities, bool checkout, CancellationToken ct)
    {
        if (!await reader.IsOrderingEnabledAsync(ct))
        {
            return NotFound();
        }

        var cart = CartCookie.Read(Request);
        var unreadable = new Dictionary<Guid, string>();
        foreach (var (variant, text) in quantities.Where(q => cart.QuantityOf(q.Key) > 0))
        {
            if (!SaleQuantity.TryParse(text, out var quantity) || !cart.TrySet(variant, quantity))
            {
                unreadable[variant] = text ?? string.Empty;
            }
        }

        CartCookie.Write(Response, cart);
        if (unreadable.Count == 0)
        {
            return Redirect(checkout ? ShopAddress.Checkout : ShopAddress.Cart);
        }

        Unreadable = unreadable;
        return await ShowAsync(cart, ct);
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

    private async Task<IActionResult> ShowAsync(ShopCart cart, CancellationToken ct)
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
            var shipping = await reader.ListPricedShippingAsync(ct);
            ShippingToman = shipping.Min(m => (decimal?)m.PriceFor(SubtotalToman));
            FreeShipping = shipping.Where(m => m.FreeFromToman is not null && m.PriceToman > 0).MinBy(m => m.FreeFromToman);
        }

        return Page();
    }
}
