using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

/// <summary>The rules for a quantity that somebody buys (SHOP.md §3).</summary>
public static class SaleQuantity
{
    public const decimal Max = 9_999_999.99m;

    /// <summary>Reads what a person typed: zero or more, with at most two decimals, as stored.</summary>
    public static bool TryParse(string? text, out decimal quantity) =>
        PersianNumber.TryParse(text, out quantity) && IsStorable(quantity);

    /// <param name="quantity">What the buyer wants.</param>
    /// <param name="min">The smallest quantity of the product.</param>
    /// <param name="step">What a larger quantity grows by.</param>
    /// <param name="available">From <see cref="Available"/>.</param>
    public static SaleQuantityProblem Check(decimal quantity, decimal min, decimal step, decimal available) =>
        available == 0 ? SaleQuantityProblem.SoldOut
        : quantity < min || (quantity - min) % step != 0 ? SaleQuantityProblem.OffStep
        : quantity > available ? SaleQuantityProblem.NotEnough
        : SaleQuantityProblem.None;

    /// <summary>What to offer instead of a quantity that cannot be bought: the nearest smaller and larger one that can.</summary>
    /// <param name="quantity">What the buyer wants.</param>
    /// <param name="min">The smallest quantity of the product.</param>
    /// <param name="step">What a larger quantity grows by.</param>
    /// <param name="available">From <see cref="Available"/>, and not zero.</param>
    /// <returns>Null on the side where there is none; never null on both.</returns>
    public static (decimal? Smaller, decimal? Larger) Nearest(decimal quantity, decimal min, decimal step, decimal available)
    {
        if (quantity < min)
        {
            return (null, min);
        }

        if (quantity > available)
        {
            return (available, null);
        }

        var smaller = min + (decimal.Floor((quantity - min) / step) * step);
        var larger = smaller == quantity ? smaller : smaller + step;
        return (smaller, larger > available ? null : larger);
    }

    /// <summary>For whole Toman, half of one rounded up (ADR-0015).</summary>
    public static decimal TotalToman(decimal priceToman, decimal quantity) =>
        decimal.Round(priceToman * quantity, 0, MidpointRounding.AwayFromZero);

    internal static bool IsStorable(decimal quantity) =>
        quantity is >= 0 and <= Max && decimal.IsInteger(quantity * 100);

    /// <returns>The largest quantity that can be bought from the stock; zero when it is sold out.</returns>
    internal static decimal Available(decimal stock, decimal min, decimal step) =>
        stock < min ? 0 : min + (decimal.Floor((stock - min) / step) * step);
}
