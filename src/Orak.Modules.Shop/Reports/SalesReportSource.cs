using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Reports;

public sealed record SalesReportSource(OrderSource Source, int Orders, decimal SalesToman);
