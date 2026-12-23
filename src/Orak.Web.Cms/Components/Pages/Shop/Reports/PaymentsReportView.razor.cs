using Orak.Modules.Shop.Reports;
using Orak.SharedKernel.Results;

namespace Orak.Web.Cms.Components.Pages.Shop.Reports;

public sealed partial class PaymentsReportView
{
    private const int PageSize = 50;

    private PaymentsReport? _report;

    protected override string Path => "/shop/reports/payments";

    private int CurrentPage => Math.Clamp(PageNumber ?? 1, 1, ((_report!.Items.Count - 1) / PageSize) + 1);

    protected override async Task<Result> LoadAsync()
    {
        var report = await ReportService.GetAsync(Range, CancellationToken.None);
        if (report.IsSuccess)
        {
            _report = report.Value;
        }

        return report;
    }
}
