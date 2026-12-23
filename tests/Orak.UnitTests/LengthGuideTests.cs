using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Shouldly;

namespace Orak.UnitTests;

[Trait("Feature", "F-SHP-44")]
public sealed class LengthGuideTests
{
    [Fact]
    public void First_HasEveryGarmentAndSize_AndTakesLessOfAWiderFabric()
    {
        var first = LengthGuideNumbers.First;

        first.Garments.Select(g => g.Kind).ShouldBe(Enum.GetValues<GarmentKind>());
        first.SizePercents.Count.ShouldBe(LengthGuideNumbers.SizeCount);
        first.SizePercents.ShouldBeInOrder();
        LengthGuideService.Validate(LengthGuideService.First()).Value.ToJson().ShouldBe(first.ToJson());
    }

    [Fact]
    public void Json_KeepsTheNumbers_AndFillsInWhatIsNew()
    {
        var changed = LengthGuideNumbers.First with
        {
            Garments = [.. LengthGuideNumbers.First.Garments.Select(g => g with { Narrow = 9, IsShown = false })],
            PatternPercent = 25,
        };
        LengthGuideNumbers.FromJson(changed.ToJson()).ToJson().ShouldBe(changed.ToJson());

        var old = LengthGuideNumbers.FromJson("""{"Garments":[{"Kind":"Dress","Narrow":4,"Wide":3,"IsShown":true}],"PatternPercent":5}""");
        old.Garments.Count.ShouldBe(LengthGuideNumbers.First.Garments.Count);
        old.Garments.Single(g => g.Kind == GarmentKind.Dress).Wide.ShouldBe(3);
        old.PatternPercent.ShouldBe(5);
        old.SizePercents.ShouldBe(LengthGuideNumbers.First.SizePercents);
        LengthGuideNumbers.FromJson("{}").Garments.ShouldBe(LengthGuideNumbers.First.Garments);
    }

    [Theory]
    [InlineData("2", "1.5", "10", null, null)]
    [InlineData("x", "1.5", "10", "shop.guide.length_invalid", "Garments-0-Narrow")]
    [InlineData("0", "1.5", "10", "shop.guide.length_invalid", "Garments-0-Narrow")]
    [InlineData("20.5", "1.5", "10", "shop.guide.length_invalid", "Garments-0-Narrow")]
    [InlineData("2", "2.1", "10", "shop.guide.wide_takes_more", "Garments-0-Wide")]
    [InlineData("2", "1.5", "101", "shop.guide.percent_invalid", "Sizes-1-Percent")]
    [InlineData("2", "1.5", "1.5", "shop.guide.percent_invalid", "Sizes-1-Percent")]
    [InlineData("2", "1.5", "", "shop.guide.percent_invalid", "Sizes-1-Percent")]
    public void Validate_NamesTheField(string narrow, string wide, string percent, string? code, string? field)
    {
        var input = LengthGuideService.First();
        (input.Garments[0].Narrow, input.Garments[0].Wide, input.Sizes[1].Percent) = (narrow, wide, percent);

        var error = LengthGuideService.Validate(input).Error;

        (error?.Code, error?.Details?["field"]).ShouldBe((code, field));
    }

    [Theory]
    [Trait("Feature", "F-SHP-43")]
    [InlineData("curtain, tablecloth", "curtain", 1)]
    [InlineData("for curtains and shirts", "curtain shirt", 2)]
    [InlineData("Curtain", "curtain", 1)]
    [InlineData("cotton", "cot", 0)]
    [InlineData("\u067E\u0631\u062F\u0647\u200C\u0627\u06CC", "\u067E\u0631\u062F\u0647", 1)]
    [InlineData("\u0643\u062A \u0648 \u0634\u0644\u0648\u0627\u0631", "\u06A9\u062A \u0634\u0644\u0648\u0627\u0631", 2)]
    [InlineData("\u06A9\u062A\u0627\u0646", "\u06A9\u062A", 0)]
    [InlineData(null, "curtain", 0)]
    public void Purpose_IsFoundInWhatTheStaffWrote(string? usage, string words, int expected) =>
        FabricPurpose.Count(usage, words).ShouldBe(expected);
}
