using Orak.Modules.Shop.Reports;
using Orak.SharedKernel.Results;

namespace Orak.Web.Cms.Components.Pages.Shop.Reports;

public sealed partial class SalesReportView
{
    private SalesReport? _report;
    private IReadOnlyList<ColumnChartItem> _columns = [];

    protected override string Path => "/shop/reports/sales";

    private bool IsMonthly => _report!.Range.Days > SalesReportService.MaxDailyDays;

    protected override async Task<Result> LoadAsync()
    {
        var report = await ReportService.GetAsync(Range, CancellationToken.None);
        if (report.IsSuccess)
        {
            _report = report.Value;
            _columns = [.. _report.Buckets.Select(b => new ColumnChartItem(ShortName(b), NameOf(b.From, b.To), b.SalesToman, ReportTexts.Money(L, b.SalesToman)))];
        }

        return report;
    }

    /// <returns>The day and the month without the year; for a month its name alone.</returns>
    private string ShortName(SalesBucket bucket)
    {
        var words = Dates.FormatDate(bucket.From).Split(' ');
        return IsMonthly ? words[1] : $"{words[0]} {words[1]}";
    }
}
