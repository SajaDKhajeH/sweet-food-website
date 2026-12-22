using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Text;

namespace Orak.UnitTests;

[Trait("Feature", "F-SHP-15")]
public sealed class SearchTextTests
{
    [Theory]
    [InlineData("پلی‌استر", "پلیاستر")]
    [InlineData("Poly-Ester X", "polyesterx")]
    [InlineData("آأإ ؤ ئ ة ۀ", "اااویهه")]
    [InlineData(null, "")]
    public void Fold_LeavesOneSpelling(string? text, string expected) => SearchText.Fold(text).ShouldBe(expected);

    [Fact]
    public void Words_AreSeparateAndBounded()
    {
        SearchText.Words(" مخمل  پلی‌استر % مخمل ").ShouldBe(["مخمل", "پلی", "استر"]);
        SearchText.Words("% _ !").ShouldBeEmpty();
        SearchText.Words(string.Join(' ', Enumerable.Range(0, 100))).Count.ShouldBe(8);
    }

    [Theory]
    [InlineData("۹۵٪ پنبه، ۵٪ ویسکوز", "پنبه|ویسکوز")]
    [InlineData("55% لینن 45% پنبه", "لینن|پنبه")]
    [InlineData("80 درصد پنبه و 20 درصد پلی استر", "پنبه|پلی استر")]
    [InlineData("پلی‌استر: ۹۷٫۵٪ / اسپندکس (۲٫۵٪)", "پلی‌استر|اسپندکس")]
    [InlineData("فایبرگلاس با روکش پی‌وی‌سی", "فایبرگلاس با روکش پی‌وی‌سی")]
    [InlineData("ویسکوز", "ویسکوز")]
    [InlineData("100%", "")]
    [InlineData(null, "")]
    public void Materials_AreReadOutOfACompositionTypedFreely(string? composition, string expected) =>
        FabricMaterials.Of(composition).ShouldBe(expected.Split('|', StringSplitOptions.RemoveEmptyEntries));
}
