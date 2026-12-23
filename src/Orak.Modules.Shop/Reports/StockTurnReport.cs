namespace Orak.Modules.Shop.Reports;

/// <param name="Days">How many were looked at, until now.</param>
/// <param name="Selling">Those with a sale, the one that is gone first at the top.</param>
/// <param name="Unsold">Those without one, the most valuable first. New ones are left out: they had no time yet.</param>
/// <param name="UnsoldValueToman">Of all of them; null for somebody who may not see money.</param>
public sealed record StockTurnReport(
    int Days, IReadOnlyList<StockTurnItem> Selling, IReadOnlyList<StockTurnItem> Unsold, decimal? UnsoldValueToman);
