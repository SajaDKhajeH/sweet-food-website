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
}
