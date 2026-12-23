using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Reports;
using Orak.SharedKernel.Text;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Pages.Shop.Reports;

/// <summary>How the numbers of a report are written.</summary>
internal static class ReportTexts
{
    // The first one keeps the sign on the left of the number between Persian words.
    private const string Minus = "\u200E\u2212";

    /// <summary>Unlike a price, it can be below zero: more went back than was sold.</summary>
    public static string Number(decimal value) =>
        value < 0 ? Minus + PersianNumber.Format(-value) : PersianNumber.Format(value);

    public static string Money(IStringLocalizer<SharedResource> localizer, decimal toman) =>
        localizer["Shop.Price.Amount", Number(toman)];

    public static string Quantity(IStringLocalizer<SharedResource> localizer, decimal quantity, SaleUnit unit) =>
        localizer["Cms.Report.Quantity", Number(quantity), SaleUnitNames.For(localizer, unit)];

    /// <returns>Metres and pieces beside each other, only what there is.</returns>
    public static string Quantity(IStringLocalizer<SharedResource> localizer, decimal metres, decimal pieces) => (metres, pieces) switch
    {
        (_, 0) => Quantity(localizer, metres, SaleUnit.Metre),
        (0, _) => Quantity(localizer, pieces, SaleUnit.Piece),
        _ => localizer["Cms.Report.Both", Quantity(localizer, metres, SaleUnit.Metre), Quantity(localizer, pieces, SaleUnit.Piece)],
    };

    public static string Percent(IStringLocalizer<SharedResource> localizer, decimal percent) =>
        localizer["Cms.Report.Percent", Number(Math.Round(percent, 1))];

    /// <returns>In hours for less than two days, otherwise in days.</returns>
    public static string Duration(IStringLocalizer<SharedResource> localizer, TimeSpan time) =>
        time < TimeSpan.FromDays(2)
            ? localizer["Cms.Report.Hours", Number(Math.Round((decimal)time.TotalHours))]
            : localizer["Cms.Report.DaysLong", Number(Math.Round((decimal)time.TotalDays, 1))];

    /// <param name="localizer">Has the texts.</param>
    /// <param name="name">Empty for what was sold over the counter.</param>
    public static string Place(IStringLocalizer<SharedResource> localizer, string name) =>
        name.Length == 0 ? localizer["Cms.Places.InStore"] : FaDigits.ToPersian(name);

    /// <param name="localizer">Has the texts.</param>
    /// <param name="group">The place in <see cref="ShippingSpeedReport.ByDays"/>.</param>
    public static string ShippedWithin(IStringLocalizer<SharedResource> localizer, int group) => group switch
    {
        0 => localizer["Cms.Speed.Day1"],
        1 => localizer["Cms.Speed.Day2"],
        2 => localizer["Cms.Speed.Day3"],
        _ => localizer["Cms.Speed.Later"],
    };

    public static string For(IStringLocalizer<SharedResource> localizer, StockState state) => state switch
    {
        StockState.SoldOut => localizer["Shop.Stock.SoldOut"],
        StockState.Low => localizer["Cms.Report.StockLow"],
        _ => localizer["Cms.Report.InStock"],
    };

    public static string For(IStringLocalizer<SharedResource> localizer, OrderOutcome outcome) => outcome switch
    {
        OrderOutcome.Sold => localizer["Cms.Unfinished.Sold"],
        OrderOutcome.Waiting => localizer["Cms.Unfinished.Waiting"],
        OrderOutcome.Expired => localizer["Cms.Unfinished.Expired"],
        OrderOutcome.CancelledUnpaid => localizer["Cms.Unfinished.CancelledUnpaid"],
        OrderOutcome.CancelledPaid => localizer["Cms.Unfinished.CancelledPaid"],
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "It has no name."),
    };

    public static string For(IStringLocalizer<SharedResource> localizer, OrderCancelReason? reason) =>
        reason is { } known ? OrderTexts.For(localizer, known) : localizer["Cms.Unfinished.NoReason"];
}
