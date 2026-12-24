namespace Orak.Modules.Shop.Reports;

/// <param name="ProductId">Null for a category or a size.</param>
/// <param name="Name">Of the product or the category; empty for a size.</param>
/// <param name="ColorName">Only for a colour that has a name.</param>
/// <param name="SizeName">Only for a size, alone or of a colour.</param>
/// <param name="Metres">Sold, less what came back.</param>
/// <param name="Pieces">Sold, less what came back.</param>
/// <param name="AmountToman">Sold, less what came back.</param>
/// <param name="Share">Of all goods in these days, in percent.</param>
public sealed record BestSellersItem(
    Guid? ProductId, string Name, string? ColorName, string? SizeName, decimal Metres, decimal Pieces, decimal AmountToman, decimal Share);
