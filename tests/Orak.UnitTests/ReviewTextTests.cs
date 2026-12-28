using Orak.Modules.Shop.Services;
using Shouldly;
using Xunit;

namespace Orak.UnitTests;

[Trait("Feature", "F-SHP-67")]
public sealed class ReviewTextTests
{
    // Written as numbers: characters that nobody sees would be lost on the next change of this file.
    private static string Text(params int[] codes) => string.Concat(codes.Select(char.ConvertFromUtf32));

    [Fact]
    public void Clean_KeepsWhatPersianAndEmojisNeed()
    {
        var persian = Text(0x0645, 0x06CC, 0x200C, 0x062E, 0x0648, 0x0627, 0x0647, 0x0645, ' ', 0x0645, 0x064F, 0x062F, 0x0651, 0x064E);
        var family = Text(0x1F469, 0x200D, 0x1F467, ' ', 0x2764, 0xFE0F, ' ', 0x1F44D, 0x1F3FD);

        ReviewRules.Clean(persian).ShouldBe(persian);
        ReviewRules.Clean(family).ShouldBe(family);
        ReviewRules.Clean("One\r\nTwo\r\n\r\nThree").ShouldBe("One\nTwo\n\nThree");
    }

    [Theory]
    [InlineData(0x202E)] // turns the text around
    [InlineData(0x2066)]
    [InlineData(0x061C)]
    [InlineData(0x200B)] // cannot be seen
    [InlineData(0x2063)]
    [InlineData(0xFEFF)]
    [InlineData(0xE0041)]
    [InlineData(0x3164)]
    [InlineData(0x0000)]
    [InlineData(0x001B)]
    public void Clean_TakesAwayWhatHidesOrTurnsText(int code)
    {
        ReviewRules.Clean("a" + Text(code) + "b").ShouldBe("ab");
        ReviewRules.Clean(Text(code, code)).ShouldBeNull();
    }

    [Fact]
    public void Clean_LeavesNoWayToMakeAPageLong()
    {
        ReviewRules.Clean("a" + string.Concat(Enumerable.Repeat("\n \n" + Text(0x200C), 200)) + "b")!.Count(c => c == '\n').ShouldBe(2);
        ReviewRules.Clean("a" + string.Concat(Enumerable.Repeat(Text(0x0651), 200)) + "b")!.Length.ShouldBe(6);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \n\t ")]
    public void Clean_OfNothing_IsNothing(string? text) => ReviewRules.Clean(text).ShouldBeNull();

    [Fact]
    public void Clean_OfJoinersAndMarksAlone_IsNothing() => ReviewRules.Clean(Text(0x200C, 0x200D, ' ', 0x0651)).ShouldBeNull();
}
