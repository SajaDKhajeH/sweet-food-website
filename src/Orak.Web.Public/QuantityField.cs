using Orak.Modules.Shop.Domain;

namespace Orak.Web.Public;

/// <summary>Where a buyer types a quantity: on the page of a product and in each line of the cart.</summary>
/// <param name="Id">Of the input.</param>
/// <param name="Name">Of the input.</param>
/// <param name="Value">As typed, or formatted.</param>
/// <param name="Unit">The unit of all quantities.</param>
/// <param name="PriceToman">For one unit.</param>
/// <param name="Min">The smallest quantity a buyer can take.</param>
/// <param name="Step">What a larger quantity grows by.</param>
/// <param name="Available">The largest quantity that can be bought now; zero when it is sold out.</param>
internal sealed record QuantityField(
    string Id,
    string Name,
    string Value,
    SaleUnit Unit,
    decimal PriceToman,
    decimal Min,
    decimal Step,
    decimal Available)
{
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
}
