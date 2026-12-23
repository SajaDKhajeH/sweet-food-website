using Orak.Modules.Shop.Reports;

namespace Orak.UnitTests;

[Trait("Feature", "F-SHP-29")]
public sealed class ReportRangeTests
{
    // The 3rd of Dey 1405.
    private static readonly DateOnly Today = new(2026, 12, 24);

    [Theory]
    [InlineData(ReportPeriod.Today, "2026-12-24", "2026-12-24", "2026-12-23", "2026-12-23")]
    [InlineData(ReportPeriod.Week, "2026-12-18", "2026-12-24", "2026-12-11", "2026-12-17")]
    [InlineData(ReportPeriod.ThisMonth, "2026-12-22", "2026-12-24", "2026-11-22", "2026-11-24")]
    [InlineData(ReportPeriod.LastMonth, "2026-11-22", "2026-12-21", "2026-10-23", "2026-11-21")]
    [InlineData((ReportPeriod)0, "2026-12-22", "2026-12-24", "2026-11-22", "2026-11-24")]
    [InlineData(ReportPeriod.Custom, "2026-12-22", "2026-12-24", "2026-11-22", "2026-11-24")]
    public void Of_ReadyPeriods_HaveTheirDaysAndThoseToCompare(ReportPeriod period, string from, string to, string before, string until)
    {
        var range = ReportRange.Of(period, Today);

        (Text(range.From), Text(range.To)).ShouldBe((from, to));
        (Text(range.Before().From), Text(range.Before().To)).ShouldBe((before, until));
    }

    [Fact]
    public void Of_ALongMonth_IsNotComparedWithDaysOfItself()
    {
        // The 31st of Farvardin, after an Esfand of 29 days.
        var before = ReportRange.Of(ReportPeriod.ThisMonth, new(2026, 4, 20)).Before();

        (Text(before.From), Text(before.To)).ShouldBe(("2026-02-20", "2026-03-20"));
    }

    [Fact]
    public void Of_GivenDays_AreTakenOnlyWhenTheyArePossible()
    {
        var range = ReportRange.Of(ReportPeriod.Custom, Today, Today.AddDays(-9), Today);
        (range.Period, range.Days).ShouldBe((ReportPeriod.Custom, 10));
        Text(range.Before().From).ShouldBe("2026-12-05");

        ReportRange.Of(ReportPeriod.Custom, Today, Today, Today.AddDays(-1)).Period.ShouldBe(ReportPeriod.ThisMonth);
        ReportRange.IsPossible(Today.AddDays(-365), Today).ShouldBeTrue();
        ReportRange.IsPossible(Today.AddDays(-366), Today).ShouldBeFalse();
    }

    private static string Text(DateOnly date) => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}
