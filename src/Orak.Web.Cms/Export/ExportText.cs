using Orak.SharedKernel.Text;
using Orak.SharedKernel.Time;

namespace Orak.Web.Cms.Export;

/// <summary>Dates of a file: in the Jalali calendar, with Latin digits so that Excel sorts and filters them like the numbers.</summary>
internal static class ExportText
{
    public static string Day(DateOnly day) => PersianText.Normalize(JalaliDate.Format(day));

    public static string Day(DateTimeOffset at) => Day(TehranTime.DayOf(at));

    public static string? Day(DateTimeOffset? at) => at is { } time ? Day(time) : null;

    public static string Time(DateTimeOffset at) => TehranTime.Of(at).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
}
