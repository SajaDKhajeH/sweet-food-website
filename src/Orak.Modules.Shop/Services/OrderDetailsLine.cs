using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A line as it was when the order was made.</summary>
/// <param name="ListPriceToman">For one unit before a discount; the same as <paramref name="PriceToman"/> without one.</param>
/// <param name="PriceToman">What one unit was sold for.</param>
/// <param name="TotalToman">Before what was taken off the whole order.</param>
public sealed record OrderDetailsLine(
    Guid VariantId,
    string ProductName,
    string? ColorName,
    SaleUnit SaleUnit,
    decimal ListPriceToman,
    decimal PriceToman,
    decimal Quantity,
    decimal TotalToman);
