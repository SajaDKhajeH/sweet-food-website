using System.Globalization;
using System.Resources;
using Orak.SharedKernel.Text;

namespace Orak.SharedKernel.Time;

public sealed class JalaliDateFormatter : IDateFormatter
{
    private static readonly PersianCalendar Calendar = new();

    private static readonly ResourceManager Strings =
        new("Orak.SharedKernel.Resources.DateResources", typeof(JalaliDateFormatter).Assembly);

    // Resolved by id so that the offset rules come from the OS time-zone database (ADR-0007).
    private static readonly TimeZoneInfo Tehran = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran");

    public string FormatDate(DateTimeOffset instant) => Format(TimeZoneInfo.ConvertTime(instant, Tehran).DateTime);

    public string FormatDate(DateOnly date) => Format(date.ToDateTime(TimeOnly.MinValue));

    public string FormatDateTime(DateTimeOffset instant)
    {
        var local = TimeZoneInfo.ConvertTime(instant, Tehran).DateTime;
        var time = FaDigits.ToPersian(local.ToString("HH:mm", CultureInfo.InvariantCulture));
        return string.Format(CultureInfo.InvariantCulture, Resource("Date.DateTimeFormat"), Format(local), time);
    }

    private static string Format(DateTime local)
    {
        var day = Calendar.GetDayOfMonth(local);
        var month = Calendar.GetMonth(local);
        var year = Calendar.GetYear(local);
        return $"{FaDigits.ToPersian(day)} {Resource($"Date.Month.{month}")} {FaDigits.ToPersian(year)}";
    }

    private static string Resource(string key) =>
        Strings.GetString(key, CultureInfo.InvariantCulture)
        ?? throw new InvalidOperationException($"Missing date resource '{key}'.");
}
