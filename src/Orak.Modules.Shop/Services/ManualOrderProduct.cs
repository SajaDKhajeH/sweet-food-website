using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A colour that the staff can sell.</summary>
/// <param name="Price">For one unit, as on the site.</param>
public sealed record ManualOrderProduct(
    Guid VariantId, string ProductName, string? ColorName, SaleUnit SaleUnit, ProductPrice Price, decimal Stock);
