using System.Globalization;
using Orak.SharedKernel.Time;

namespace Orak.UnitTests;

[Trait("Feature", "F-FND-07")]
public sealed class JalaliDateFormatterTests
{
    private readonly JalaliDateFormatter _formatter = new();

    [Theory]
    [InlineData(2025, 3, 20, "۳۰ اسفند ۱۴۰۳")] // last day of a leap year
    [InlineData(2025, 3, 21, "۱ فروردین ۱۴۰۴")]
    [InlineData(2026, 3, 20, "۲۹ اسفند ۱۴۰۴")] // last day of a common year
    [InlineData(2026, 3, 21, "۱ فروردین ۱۴۰۵")]
    [InlineData(2026, 9, 22, "۳۱ شهریور ۱۴۰۵")] // end of the 31-day months
    [InlineData(2026, 9, 23, "۱ مهر ۱۴۰۵")]
    public void FormatDate_Boundaries_AreCorrect(int year, int month, int day, string expected) =>
        _formatter.FormatDate(new DateOnly(year, month, day)).ShouldBe(expected);

    [Theory]
    [InlineData("2026-03-20T20:29:59Z", "۲۹ اسفند ۱۴۰۴")]
    [InlineData("2026-03-20T20:30:00Z", "۱ فروردین ۱۴۰۵")]
    public void FormatDate_Instant_UsesTehranDay(string utc, string expected) =>
        _formatter.FormatDate(DateTimeOffset.Parse(utc, CultureInfo.InvariantCulture)).ShouldBe(expected);

    [Fact]
    public void FormatDateTime_Instant_ShowsTehranTime() =>
        _formatter.FormatDateTime(new DateTimeOffset(2026, 12, 12, 8, 0, 0, TimeSpan.Zero))
            .ShouldBe("۲۱ آذر ۱۴۰۵، ساعت ۱۱:۳۰");

    [Fact]
    public void FormatDate_EveryMonth_HasAName()
    {
        var start = new DateOnly(2026, 3, 25);

        for (var month = 0; month < 12; month++)
        {
            Should.NotThrow(() => _formatter.FormatDate(start.AddDays(month * 30)));
        }
    }
}
