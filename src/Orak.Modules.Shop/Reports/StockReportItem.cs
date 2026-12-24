using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Reports;

/// <summary>A colour of a product, or the whole of one without colours.</summary>
/// <param name="ProductId">Of the product.</param>
/// <param name="ProductName">Of the product.</param>
/// <param name="ColorName">Null for a product without colours.</param>
/// <param name="CategoryName">Of the product.</param>
/// <param name="Unit">Of the stock.</param>
/// <param name="Stock">What can be sold now.</param>
/// <param name="State">What that means.</param>
/// <param name="ValueToman">At the price of today; null for somebody who may not see money.</param>
public sealed record StockReportItem(
    Guid ProductId,
    string ProductName,
    string? ColorName,
    string? SizeName,
    string CategoryName,
    SaleUnit Unit,
    decimal Stock,
    StockState State,
    decimal? ValueToman);
