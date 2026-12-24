namespace Orak.Modules.Shop.Reports;

/// <summary>How many people want to hear when something is back (F-SHP-55). Their numbers are not told.</summary>
/// <param name="ProductId">Of the product.</param>
/// <param name="ProductName">Of the product.</param>
/// <param name="ColorName">Null for a product without colours.</param>
/// <param name="SizeName">Null for what has no sizes.</param>
/// <param name="People">How many wait.</param>
/// <param name="Since">When the first of them came.</param>
public sealed record StockWaiting(Guid ProductId, string ProductName, string? ColorName, string? SizeName, int People, DateTimeOffset Since);
