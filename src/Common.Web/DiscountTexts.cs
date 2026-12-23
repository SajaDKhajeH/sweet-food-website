using Microsoft.Extensions.Localization;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Time;

namespace Orak.Web.Common;

/// <summary>What both apps say about a discount.</summary>
internal static class DiscountTexts
{
    /// <param name="localizer">The texts.</param>
    /// <param name="percent">Zero for one that is less than a percent.</param>
    public static string Badge(IStringLocalizer<SharedResource> localizer, int percent) =>
        percent == 0 ? localizer["Shop.Discount.Badge"] : localizer["Shop.Discount.BadgePercent", FaDigits.ToPersian(percent)];

    /// <summary>The end of a day is told by that day, another moment with its time.</summary>
    /// <param name="localizer">The texts.</param>
    /// <param name="dates">Writes the dates.</param>
    /// <param name="end">The first moment without the discount.</param>
    public static string Until(IStringLocalizer<SharedResource> localizer, IDateFormatter dates, DateTimeOffset end)
    {
        var local = TehranTime.Of(end);
        return local.TimeOfDay == TimeSpan.Zero
            ? localizer["Shop.Discount.UntilDay", dates.FormatDate(DateOnly.FromDateTime(local).AddDays(-1))]
            : localizer["Shop.Discount.UntilTime", dates.FormatDateTime(end)];
    }
}
