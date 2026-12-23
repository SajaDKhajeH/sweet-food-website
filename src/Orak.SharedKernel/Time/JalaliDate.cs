using System.Globalization;
using System.Text.RegularExpressions;
using Orak.SharedKernel.Text;

namespace Orak.SharedKernel.Time;

/// <summary>Dates of the Jalali calendar as people type them, and its months.</summary>
public static partial class JalaliDate
{
    private const char Separator = '/';

    private static readonly PersianCalendar Calendar = new();

    /// <summary>Reads year, month and day with a slash, a dash or a dot between them, in any digits.</summary>
    public static bool TryParse(string? input, out DateOnly date)
    {
        date = default;
        var match = Pattern().Match(PersianText.Normalize(input));
        if (!match.Success)
        {
            return false;
        }

        var (year, month, day) = (Part(1), Part(2), Part(3));
        if (month is < 1 or > 12 || day < 1 || day > Calendar.GetDaysInMonth(year, month))
        {
            return false;
        }

        date = DateOnly.FromDateTime(Calendar.ToDateTime(year, month, day, 0, 0, 0, 0));
        return true;

        int Part(int group) => int.Parse(match.Groups[group].ValueSpan, CultureInfo.InvariantCulture);
    }

    /// <summary>What <see cref="TryParse"/> reads, in Persian digits.</summary>
    public static string Format(DateOnly date)
    {
        var (year, month, day) = Parts(date);
        return FaDigits.ToPersian(string.Create(CultureInfo.InvariantCulture, $"{year:0000}{Separator}{month:00}{Separator}{day:00}"));
    }

    public static int YearOf(DateOnly date) => Parts(date).Year;

    /// <returns>The first day of its month.</returns>
    public static DateOnly StartOfMonth(DateOnly date) => date.AddDays(1 - Parts(date).Day);

    /// <returns>The same day so many months later, or the last one of a month that is shorter.</returns>
    public static DateOnly AddMonths(DateOnly date, int months) =>
        DateOnly.FromDateTime(Calendar.AddMonths(date.ToDateTime(TimeOnly.MinValue), months));

    private static (int Year, int Month, int Day) Parts(DateOnly date)
    {
        var day = date.ToDateTime(TimeOnly.MinValue);
        return (Calendar.GetYear(day), Calendar.GetMonth(day), Calendar.GetDayOfMonth(day));
    }

    [GeneratedRegex(@"\A(1[2-5][0-9]{2})[/.-]([0-9]{1,2})[/.-]([0-9]{1,2})\z", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
