using Microsoft.Extensions.Localization;
using Orak.Modules.Shop.Domain;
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
}
