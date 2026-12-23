namespace Orak.Modules.Shop.Reports;

/// <summary>The rules are in SHOP.md §11. Whole Toman.</summary>
/// <param name="Orders">Paid in these days.</param>
/// <param name="SalesToman">Their goods, without the shipping.</param>
/// <param name="ReturnedToman">What went back in these days, also of orders that were paid before.</param>
/// <param name="ShippingToman">Paid to the shop, less that of orders cancelled in these days.</param>
/// <param name="Metres">Sold, less what came back.</param>
/// <param name="Pieces">Sold, less what came back.</param>
public sealed record SalesFigures(
    int Orders, decimal SalesToman, decimal ReturnedToman, decimal ShippingToman, decimal Metres, decimal Pieces)
{
    public decimal NetToman => SalesToman - ReturnedToman;

    /// <summary>Null without an order.</summary>
    public decimal? AverageToman => Orders == 0 ? null : Math.Round(SalesToman / Orders);
}
