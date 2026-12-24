using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Reports;

/// <summary>How fast a colour that is in stock sells.</summary>
/// <param name="ProductId">Of the product.</param>
/// <param name="ProductName">Of the product.</param>
/// <param name="ColorName">Null for a product without colours.</param>
/// <param name="Unit">Of the quantities.</param>
/// <param name="Stock">What is left.</param>
/// <param name="Sold">In the days of the report, less what came back.</param>
/// <param name="DaysLeft">For how many days it lasts if it goes on selling like that; null when nothing was sold.</param>
/// <param name="ValueToman">Of the stock at the price of today; null for somebody who may not see money.</param>
public sealed record StockTurnItem(
    Guid ProductId, string ProductName, string? ColorName, string? SizeName, SaleUnit Unit, decimal Stock, decimal Sold, int? DaysLeft, decimal? ValueToman);
