using System.Globalization;
using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Domain;

namespace Orak.Web.Public;

/// <summary>Where a buyer types a quantity: on the page of a product and in each line of the cart.</summary>
/// <param name="Id">Of the input.</param>
/// <param name="Name">Of the input.</param>
/// <param name="Value">As typed, or formatted.</param>
/// <param name="Unit">The unit of all quantities.</param>
/// <param name="Price">For one unit, by quantity.</param>
/// <param name="Min">The smallest quantity a buyer can take.</param>
/// <param name="Step">What a larger quantity grows by.</param>
/// <param name="Available">The largest quantity that can be bought now; zero when it is sold out.</param>
internal sealed record QuantityField(
    string Id,
    string Name,
    string Value,
    SaleUnit Unit,
    ProductPrice Price,
    decimal Min,
    decimal Step,
    decimal Available)
{
    /// <summary>For the script: the steps after the first as "5:380000;10:360000"; null when there are none.</summary>
    public string? Tiers => TiersOf(Price);

    /// <summary>The page goes to this field, if something is wrong with it.</summary>
    public bool TakesFocus { get; init; }

    /// <summary>Zero takes the line out of the cart.</summary>
    public bool CanBeZero { get; init; }

    /// <summary>Chosen with the tape measure of METRE-PICKER.md. In the cart there is no room for it.</summary>
    public bool IsMeasured { get; init; }

    /// <summary>A button beside the label opens the guide of <see cref="LengthGuideModel"/>.</summary>
    public bool HasGuide { get; init; }

    /// <summary>Of the cloth on the tape measure, <c>#rrggbb</c>; null when it is not known.</summary>
    public string? ColorHex { get; init; }

    public static string? TiersOf(ProductPrice price) => price.HasTiers
        ? string.Join(';', price.Steps.Skip(1).Select(s => string.Create(CultureInfo.InvariantCulture, $"{s.From:0.##}:{s.Toman:0}")))
        : null;
}
