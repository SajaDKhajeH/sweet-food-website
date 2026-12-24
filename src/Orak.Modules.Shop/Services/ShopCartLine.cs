using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A line of a cart with what the catalogue says about it now.</summary>
/// <param name="ProductId">The product.</param>
/// <param name="VariantId">The variant.</param>
/// <param name="CategoryId">The category of the product.</param>
/// <param name="ProductName">The name of its product.</param>
/// <param name="ProductSlug">The address of its product.</param>
/// <param name="ColorName">Null for a product without colours.</param>
/// <param name="SizeName">Null for what has no sizes; may be <see cref="SizeNames.MadeToMeasure"/>.</param>
/// <param name="Image">In this colour, or else the cover.</param>
/// <param name="SaleUnit">The unit of the price and the quantities.</param>
/// <param name="Price">For one unit, by quantity.</param>
/// <param name="MinQuantity">The smallest quantity a buyer can take.</param>
/// <param name="QuantityStep">What a larger quantity grows by.</param>
/// <param name="Available">The largest quantity that can be bought now; zero when it is sold out.</param>
/// <param name="Quantity">What the buyer wants.</param>
/// <param name="AskedMeasures">Of the buyer; none for what is not sewn to measure.</param>
/// <param name="PreparationDays">Working days to sew it; null for what is ready.</param>
public sealed record ShopCartLine(
    Guid ProductId,
    Guid VariantId,
    Guid CategoryId,
    string ProductName,
    string ProductSlug,
    string? ColorName,
    string? SizeName,
    MediaImage? Image,
    SaleUnit SaleUnit,
    ProductPrice Price,
    decimal MinQuantity,
    decimal QuantityStep,
    decimal Available,
    decimal Quantity,
    IReadOnlyList<BodyMeasure> AskedMeasures,
    int? PreparationDays)
{
    public bool IsMadeToMeasure => SizeName == SizeNames.MadeToMeasure;

    public SaleQuantityProblem Problem => SaleQuantity.Check(Quantity, MinQuantity, QuantityStep, Available);

    /// <summary>For one unit, with the discount of this quantity.</summary>
    public decimal PriceToman => Price.At(Quantity).Toman;

    public bool IsDiscounted => PriceToman < Price.ListToman;

    public decimal TotalToman => SaleQuantity.TotalToman(PriceToman, Quantity);

    /// <summary>What it would cost without a discount.</summary>
    public decimal ListTotalToman => SaleQuantity.TotalToman(Price.ListToman, Quantity);

    /// <returns>The next cheaper step, if there is enough for it.</returns>
    public PriceStep? NextStep => Price.After(Quantity) is { } step && step.From <= Available ? step : null;
}
