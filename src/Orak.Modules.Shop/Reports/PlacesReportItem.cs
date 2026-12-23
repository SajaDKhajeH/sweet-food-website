namespace Orak.Modules.Shop.Reports;

/// <param name="Name">Of the province, the city or the way of shipping; empty for what was sold over the counter.</param>
/// <param name="Region">The province of a city.</param>
/// <param name="Orders">Paid in these days.</param>
/// <param name="GoodsToman">Sold, less what came back.</param>
/// <param name="ShippingToman">Paid to the shop for the shipping.</param>
public sealed record PlacesReportItem(string Name, string? Region, int Orders, decimal GoodsToman, decimal ShippingToman);
