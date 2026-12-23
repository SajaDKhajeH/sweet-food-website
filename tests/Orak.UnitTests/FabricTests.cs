using Orak.Modules.Shop.Services;

namespace Orak.UnitTests;

[Trait("Feature", "F-SHP-18")]
public sealed class FabricTests
{
    // Colours of a real list of fabrics, by the names their sellers gave them.
    [Theory]
    [InlineData("#f7f7f5", ColorFamily.White)]
    [InlineData("#ffffff", ColorFamily.White)]
    [InlineData("#000000", ColorFamily.Black)]
    [InlineData("#26262a", ColorFamily.Black)]
    [InlineData("#85868a", ColorFamily.Grey)]
    [InlineData("#adafb5", ColorFamily.Grey)]
    [InlineData("#ece4d6", ColorFamily.Beige)] // milk
    [InlineData("#c0a57d", ColorFamily.Beige)] // dark cream
    [InlineData("#a58f70", ColorFamily.Brown)] // khaki
    [InlineData("#5a3a22", ColorFamily.Brown)]
    [InlineData("#ad5f43", ColorFamily.Brown)] // brick
    [InlineData("#B3202C", ColorFamily.Red)]
    [InlineData("#6b1526", ColorFamily.Red)] // burgundy
    [InlineData("#6b1030", ColorFamily.Red)]
    [InlineData("#e3b9bd", ColorFamily.Pink)]
    [InlineData("#c2185b", ColorFamily.Pink)]
    [InlineData("#ff8800", ColorFamily.Orange)]
    [InlineData("#b9862f", ColorFamily.Yellow)] // mustard
    [InlineData("#ffe14a", ColorFamily.Yellow)]
    [InlineData("#7b7c56", ColorFamily.Green)] // olive
    [InlineData("#12483c", ColorFamily.Green)]
    [InlineData("#1a2548", ColorFamily.Blue)] // navy
    [InlineData("#9cbcd8", ColorFamily.Blue)]
    [InlineData("#6a2c91", ColorFamily.Purple)]
    [InlineData("#c8a2c8", ColorFamily.Purple)]
    [InlineData(null, null)]
    [InlineData("red", null)]
    [InlineData("#12345", null)]
    [InlineData("#zzzzzz", null)]
    public void ColorFamily_IsWhatPeopleCallIt(string? hex, ColorFamily? family) => ColorFamilies.Of(hex).ShouldBe(family);

    [Theory]
    [InlineData(null, "")]
    [InlineData("مانتو، شومیز , پرده؛ كت", "مانتو|شومیز|پرده|کت")]
    [InlineData("پیراهن مردانه و زنانه\nشال/روسری.", "پیراهن مردانه و زنانه|شال|روسری")]
    [InlineData("،، - ،", "")]
    [InlineData("این پارچه برای همه لباس‌های زمستانی مناسب است، پالتو", "پالتو")]
    public void Usages_AreReadOutOfFreeText(string? text, string expected) =>
        string.Join('|', FabricUsages.Of(text)).ShouldBe(expected);
}
