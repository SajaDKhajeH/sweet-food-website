using Orak.SharedKernel.Time;

namespace Orak.UnitTests;

[Trait("Feature", "F-SHP-29")]
public sealed class JalaliDateTests
{
    [Theory]
    [InlineData("۱۴۰۵/۱۰/۰۱", "2026-12-22")]
    [InlineData(" 1405-10-1 ", "2026-12-22")]
    [InlineData("1403/12/30", "2025-03-20")] // a leap year
    [InlineData("1404/12/30", null)]
    [InlineData("1405/07/31", null)]
    [InlineData("1405/13/01", null)]
    [InlineData("1405/00/01", null)]
    [InlineData("1405/01/00", null)]
    [InlineData("2026/12/22", null)]
    [InlineData("05/10/01", null)]
    [InlineData("1405/10", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void TryParse_ReadsOnlyDaysThatExist(string? text, string? expected)
    {
        JalaliDate.TryParse(text, out var date).ShouldBe(expected is not null);
        if (expected is not null)
        {
            date.ShouldBe(DateOnly.Parse(expected, System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    [Fact]
    public void Format_IsReadBack()
    {
        var date = new DateOnly(2026, 12, 24);

        JalaliDate.Format(date).ShouldBe("۱۴۰۵/۱۰/۰۳");
        JalaliDate.TryParse(JalaliDate.Format(date), out var read).ShouldBeTrue();
        read.ShouldBe(date);
    }

    [Fact]
    public void Months_StartOnTheirFirstDayAndCanBeAdded()
    {
        JalaliDate.StartOfMonth(new(2026, 12, 24)).ShouldBe(new(2026, 12, 22));
        JalaliDate.StartOfMonth(new(2026, 12, 22)).ShouldBe(new(2026, 12, 22));
        JalaliDate.AddMonths(new(2026, 12, 22), -1).ShouldBe(new(2026, 11, 22));
        JalaliDate.AddMonths(new(2026, 9, 22), 1).ShouldBe(new(2026, 10, 22), "Mehr has 30 days, Shahrivar 31");
    }

    [Fact]
    public void Year_ChangesOnNowruz()
    {
        JalaliDate.YearOf(new(2027, 3, 20)).ShouldBe(1405);
        JalaliDate.YearOf(new(2027, 3, 21)).ShouldBe(1406);
    }
}
