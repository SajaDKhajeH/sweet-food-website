using Microsoft.Extensions.Time.Testing;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Text;

namespace Orak.UnitTests;

[Trait("Feature", "F-SHP-19")]
[Trait("Feature", "F-IDN-09")]
public class OneTimeCodeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Right_InAnySpelling_AndMoreThanOnce()
    {
        var (code, digits) = OneTimeCode.Create(Now);

        digits.ShouldMatch("^[0-9]{6}$");
        code.TryPass($" {FaDigits.ToPersian(digits[..3])} {digits[3..]} ", Now).ShouldBeTrue();
        code.TryPass(digits, Now.AddHours(1)).ShouldBeTrue();
        code.TryPass("x", Now).ShouldBeFalse();
    }

    [Fact]
    public void Wrong_FiveTimes_EndsIt()
    {
        var (code, digits) = OneTimeCode.Create(Now);
        foreach (var wrong in new[] { null, string.Empty, "12345", digits + "0", new string('1', 1000) })
        {
            code.TryPass(wrong, Now).ShouldBeFalse();
        }

        code.TryPass(digits, Now).ShouldBeFalse();
    }

    [Fact]
    public void TooLate_IsRefused()
    {
        var (code, digits) = OneTimeCode.Create(Now);

        code.TimeLeft(Now.AddSeconds(30)).ShouldBe(TimeSpan.FromSeconds(90));
        code.TimeLeft(Now.AddMinutes(3)).ShouldBe(TimeSpan.Zero);
        code.TryPass(digits, Now.AddMinutes(2)).ShouldBeFalse();
    }

    [Fact]
    public void Counter_CountsInEveryBudgetOrInNone()
    {
        var clock = new FakeTimeProvider(Now);
        var counter = new SendCounter(clock);
        bool Send(string mobile) => counter.TryCount(
            new SendBudget(mobile, 2, TimeSpan.FromMinutes(15)), new SendBudget("shop", 3, TimeSpan.FromHours(1)));

        (Send("a"), Send("a"), Send("a")).ShouldBe((true, true, false));

        // The refused one took nothing from the shop.
        (Send("b"), Send("b")).ShouldBe((true, false));
        clock.Advance(TimeSpan.FromMinutes(15));
        Send("a").ShouldBeFalse();
        clock.Advance(TimeSpan.FromMinutes(45));
        Send("a").ShouldBeTrue();
    }
}
