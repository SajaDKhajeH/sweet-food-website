namespace Orak.Modules.Shop.Reports;

public sealed record BuyerPage(IReadOnlyList<BuyerItem> Items, int TotalCount);
