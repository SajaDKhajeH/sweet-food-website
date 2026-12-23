namespace Orak.Modules.Shop.Reports;

/// <param name="Range">Its days.</param>
/// <param name="Figures">Of these days.</param>
/// <param name="Compared">The days before that they are compared with.</param>
/// <param name="Before">Of those.</param>
/// <param name="Buckets">Every one of the range, also without a sale.</param>
/// <param name="Sources">Where the orders came from; only what there was.</param>
public sealed record SalesReport(
    ReportRange Range,
    SalesFigures Figures,
    ReportRange Compared,
    SalesFigures Before,
    IReadOnlyList<SalesBucket> Buckets,
    IReadOnlyList<SalesReportSource> Sources)
{
    public bool IsEmpty => Figures is { Orders: 0, ReturnedToman: 0, ShippingToman: 0 };
}
