using System.Text.RegularExpressions;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

/// <summary>The rules for a quantity that somebody buys (SHOP.md §3).</summary>
public static partial class SaleQuantity
{
    public const decimal Max = 9_999_999.99m;

    /// <summary>The lengths that most people buy.</summary>
    private static readonly decimal[] Usual = [0.5m, 1, 1.5m, 2, 3, 4, 5, 10];

    /// <summary>
    /// Reads what a person typed: zero or more, with at most two decimals, as stored. Unlike a price, a quantity may have a
    /// slash for the decimal point, the way it is written by hand, and its unit behind it.
    /// </summary>
    public static bool TryParse(string? text, out decimal quantity)
    {
        var number = UnitAtEnd().Replace(PersianText.Normalize(text), string.Empty);
        if (number.Count(c => c == '/') == 1)
        {
            number = number.Replace('/', '.');
        }

        return PersianNumber.TryParse(number, out quantity) && IsStorable(quantity);
    }

    /// <summary>What to offer for choosing at once: at most five lengths that can be bought, or none if there is no choice.</summary>
    /// <param name="min">The smallest quantity of the product.</param>
    /// <param name="step">What a larger quantity grows by.</param>
    /// <param name="available">From <see cref="Available"/>.</param>
    public static IReadOnlyList<decimal> Quick(decimal min, decimal step, decimal available)
    {
        var possible = Usual.Where(q => Check(q, min, step, available) == SaleQuantityProblem.None).ToList();
        var most = possible.Count > 5 ? possible.Where(q => q is not (0.5m or 4)).Take(5).ToList() : possible;
        return most.Count > 1 ? most : [];
    }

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

    // The Persian words for metre and piece.
    [GeneratedRegex(@"\s*(?:\u0645\u062A\u0631|\u0639\u062F\u062F)\z", RegexOptions.CultureInvariant)]
    private static partial Regex UnitAtEnd();
}
