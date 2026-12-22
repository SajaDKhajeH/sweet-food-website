using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A line of a cart with what the catalogue says about it now.</summary>
/// <param name="ProductId">The product.</param>
/// <param name="VariantId">The variant.</param>
/// <param name="ProductName">The name of its product.</param>
/// <param name="ProductSlug">The address of its product.</param>
/// <param name="ColorName">Null for a product without colours.</param>
/// <param name="Image">In this colour, or else the cover.</param>
/// <param name="SaleUnit">The unit of the price and the quantities.</param>
/// <param name="PriceToman">For one unit.</param>
/// <param name="MinQuantity">The smallest quantity a buyer can take.</param>
/// <param name="QuantityStep">What a larger quantity grows by.</param>
/// <param name="Available">The largest quantity that can be bought now; zero when it is sold out.</param>
/// <param name="Quantity">What the buyer wants.</param>
public sealed record ShopCartLine(
    Guid ProductId,
    Guid VariantId,
    string ProductName,
    string ProductSlug,
    string? ColorName,
    MediaImage? Image,
    SaleUnit SaleUnit,
    decimal PriceToman,
    decimal MinQuantity,
    decimal QuantityStep,
    decimal Available,
    decimal Quantity)
{
    public SaleQuantityProblem Problem => SaleQuantity.Check(Quantity, MinQuantity, QuantityStep, Available);

    public decimal TotalToman => SaleQuantity.TotalToman(PriceToman, Quantity);
}
