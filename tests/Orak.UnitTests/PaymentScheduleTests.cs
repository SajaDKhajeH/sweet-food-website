using Orak.Modules.Shop.Services;

namespace Orak.UnitTests;

[Trait("Feature", "F-SHP-08")]
public sealed class PaymentScheduleTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 23, 8, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(2, 3)]
    [InlineData(10, 12)]
    [InlineData(29, 30)] // the end of the time to pay is not slept through
    [InlineData(30, 36)]
    [InlineData(300, 360)]
    [InlineData(1200, 1260)]
    public void WhilePending_AsksLessOftenTheOlderItIs(int age, int next) =>
        PaymentSchedule.WhilePending(Start, Start.AddMinutes(age)).ShouldBe(Start.AddMinutes(next));

    [Fact]
    public void AfterFailure_AsksSomeTimesMoreAndThenNoMore()
    {
        var hours = new List<double>();
        DateTimeOffset? next = Start.AddMinutes(30);
        while ((next = PaymentSchedule.AfterFailure(Start, next.Value)) is { } at)
        {
            hours.Add((at - Start).TotalHours);
        }

        hours.ShouldBe([1, 2, 4, 8, 16, 32]);
    }
}
