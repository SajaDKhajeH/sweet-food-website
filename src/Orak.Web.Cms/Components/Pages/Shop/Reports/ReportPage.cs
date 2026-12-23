using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Reports;
using Orak.SharedKernel.Time;
using Orak.Web.Cms.Components.Shared;

namespace Orak.Web.Cms.Components.Pages.Shop.Reports;

/// <summary>A report about some days, which live in the address like the filter of a list.</summary>
public abstract class ReportPage : ListPage
{
    [SupplyParameterFromQuery(Name = "period")]
    public int? PeriodNumber { get; set; }

    [SupplyParameterFromQuery(Name = "from")]
    public DateOnly? From { get; set; }

    [SupplyParameterFromQuery(Name = "to")]
    public DateOnly? To { get; set; }

    [SupplyParameterFromQuery(Name = "page")]
    public int? PageNumber { get; set; }

    [Inject]
    protected IDateFormatter Dates { get; set; } = null!;

    [Inject]
    private TimeProvider Clock { get; set; } = null!;

    protected ReportRange Range =>
        ReportRange.Of((ReportPeriod)(PeriodNumber ?? 0), TehranTime.DayOf(Clock.GetUtcNow()), From, To);

    protected void ShowRange(ReportRange range) => Show(new Dictionary<string, object?>
    {
        ["period"] = (int)range.Period,
        ["from"] = range.Period == ReportPeriod.Custom ? range.From : null,
        ["to"] = range.Period == ReportPeriod.Custom ? range.To : null,
        ["page"] = null,
    });

    protected void ShowPage(int? page) => Show(new Dictionary<string, object?> { ["page"] = page });

    protected LocalizedString NameOf(ReportRange range) => NameOf(range.From, range.To);

    protected LocalizedString NameOf(DateOnly from, DateOnly to) =>
        from == to ? L["Cms.Report.Day", Dates.FormatDate(from)] : L["Cms.Report.Days", Dates.FormatDate(from), Dates.FormatDate(to)];
}
