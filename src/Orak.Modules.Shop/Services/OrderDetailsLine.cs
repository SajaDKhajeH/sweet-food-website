using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A line as it was when the order was made.</summary>
public sealed record OrderDetailsLine(
    Guid VariantId,
    string ProductName,
    string? ColorName,
    SaleUnit SaleUnit,
    decimal PriceToman,
    decimal Quantity,
    decimal TotalToman);
