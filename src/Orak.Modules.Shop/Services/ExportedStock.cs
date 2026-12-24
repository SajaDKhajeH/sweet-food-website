using Orak.Modules.Shop.Domain;
using Orak.SharedKernel.Publishing;

namespace Orak.Modules.Shop.Services;

/// <summary>A colour of a product, for a list to count the stock with.</summary>
/// <param name="IsActive">Whether visitors may choose the colour.</param>
/// <param name="LowStockQuantity">What counts as little for it; null when nothing does.</param>
public sealed record ExportedStock(
    string ProductName,
    string? ColorName,
    string? SizeName,
    string CategoryName,
    PublishStatus Status,
    bool IsActive,
    SaleUnit Unit,
    decimal PriceToman,
    decimal Stock,
    decimal? LowStockQuantity);
