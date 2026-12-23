using Microsoft.AspNetCore.Components;
using Orak.Modules.Shop.Reports;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;
using Orak.Web.Cms.Components.Shared;

namespace Orak.Web.Cms.Components.Pages.Shop.Reports;

public sealed partial class StockReportView
{
    private StockReport? _report;
    private IReadOnlyList<ShopCategoryItem>? _categories;

    [SupplyParameterFromQuery(Name = "category")]
    public Guid? Category { get; set; }

    [SupplyParameterFromQuery(Name = "state")]
    public int? State { get; set; }

    [SupplyParameterFromQuery(Name = "page")]
    public int? PageNumber { get; set; }

    protected override string Path => "/shop/reports/stock";

    private StockState? ChosenState => State is { } state && Enum.IsDefined((StockState)state) ? (StockState)state : null;

    protected override async Task<Result> LoadAsync()
    {
        if (_categories is null)
        {
            var categories = await CategoryService.ListAsync(CancellationToken.None);
            if (!categories.IsSuccess)
            {
                return categories;
            }

            _categories = categories.Value;
        }

        var report = await ReportService.GetAsync(new StockReportFilter(Category, ChosenState), PageNumber ?? 1, CancellationToken.None);
        if (report.IsSuccess)
        {
            _report = report.Value;
        }

        return report;
    }

    private void ShowFilter(Guid? category, StockState? state) => Show(new Dictionary<string, object?>
    {
        ["category"] = category,
        ["state"] = (int?)state,
        ["page"] = null,
    });

    private string CategoryName(Guid? id) =>
        FaDigits.ToPersian(_categories!.FirstOrDefault(c => c.Id == id)?.Name ?? L["Cms.List.All"]);

    private static StatusTone ToneOf(StockState state) => state switch
    {
        StockState.SoldOut => StatusTone.Problem,
        StockState.Low => StatusTone.Waiting,
        _ => StatusTone.Done,
    };
}
