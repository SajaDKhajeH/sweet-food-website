using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A colour, or a size of it, that the staff can sell.</summary>
/// <param name="Price">For one unit, as on the site.</param>
/// <param name="AskedMeasures">Of the buyer; none for what is not sewn to measure.</param>
public sealed record ManualOrderProduct(
    Guid VariantId,
    string ProductName,
    string? ColorName,
    string? SizeName,
    SaleUnit SaleUnit,
    ProductPrice Price,
    decimal Stock,
    IReadOnlyList<BodyMeasure> AskedMeasures);
