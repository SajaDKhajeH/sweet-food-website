using System.Globalization;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// What a buyer wants, as kept in a cookie: variants and quantities, nothing else (ADR-0015). The buyer can write
/// anything into it, so it is a wish until the database confirms it.
/// </summary>
public sealed class ShopCart
{
    public const int MaxLines = 30;

    private const char BetweenLines = '_';
    private const char BeforeQuantity = '-';

    private readonly List<ShopCartEntry> _entries;

    private ShopCart(List<ShopCartEntry> entries) => _entries = entries;

    /// <summary>In the order they were added.</summary>
    public IReadOnlyList<ShopCartEntry> Entries => _entries;

    /// <summary>Whatever cannot be read is left out.</summary>
    public static ShopCart Parse(string? text)
    {
        var cart = new ShopCart([]);
        foreach (var line in (text ?? string.Empty).Split(BetweenLines, MaxLines + 1).Take(MaxLines))
        {
            var separator = line.IndexOf(BeforeQuantity, StringComparison.Ordinal);
            if (separator > 0
                && Guid.TryParseExact(line[..separator], "N", out var variant)
                && decimal.TryParse(
                    line[(separator + 1)..], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var quantity)
                && quantity > 0
                && cart.QuantityOf(variant) == 0)
            {
                cart.TrySet(variant, quantity);
            }
        }

        return cart;
    }

    /// <summary>Has only characters that need no encoding in a cookie.</summary>
    public override string ToString() => string.Join(
        BetweenLines,
        _entries.Select(e => string.Create(
            CultureInfo.InvariantCulture, $"{e.VariantId:N}{BeforeQuantity}{e.Quantity:0.##}")));

    /// <returns>Zero when the variant is not in the cart.</returns>
    public decimal QuantityOf(Guid variantId) => _entries.Find(e => e.VariantId == variantId)?.Quantity ?? 0;

    /// <summary>Changes the quantity of a variant or adds it; zero removes it.</summary>
    /// <returns>False when the cart is full or the quantity cannot be stored; nothing has changed then.</returns>
    public bool TrySet(Guid variantId, decimal quantity)
    {
        if (!SaleQuantity.IsStorable(quantity))
        {
            return false;
        }

        var index = _entries.FindIndex(e => e.VariantId == variantId);
        if (quantity == 0)
        {
            Remove(variantId);
        }
        else if (index >= 0)
        {
            _entries[index] = new ShopCartEntry(variantId, quantity);
        }
        else if (_entries.Count < MaxLines)
        {
            _entries.Add(new ShopCartEntry(variantId, quantity));
        }
        else
        {
            return false;
        }

        return true;
    }

    public void Remove(Guid variantId) => _entries.RemoveAll(e => e.VariantId == variantId);
}
