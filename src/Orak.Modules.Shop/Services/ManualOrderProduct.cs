using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A colour that the staff can sell.</summary>
public sealed record ManualOrderProduct(
    Guid VariantId, string ProductName, string? ColorName, SaleUnit SaleUnit, decimal PriceToman, decimal Stock);
