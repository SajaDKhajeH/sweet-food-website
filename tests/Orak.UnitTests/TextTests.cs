using Orak.SharedKernel.Text;

namespace Orak.UnitTests;

[Trait("Feature", "F-FND-02")]
public sealed class TextTests
{
    [Theory]
    [InlineData("۰۱۲۳۴۵۶۷۸۹", "0123456789")]
    [InlineData("٠١٢٣٤٥٦٧٨٩", "0123456789")]
    [InlineData("abc ۱۲", "abc 12")]
    [InlineData(null, "")]
    public void ToAsciiDigits_PersianAndArabicDigits_AreConverted(string? input, string expected) =>
        PersianText.ToAsciiDigits(input).ShouldBe(expected);

    [Fact]
    public void Normalize_ArabicYehAndKaf_BecomePersian() =>
        PersianText.Normalize("  يك ").ShouldBe("یک");

    [Fact]
    public void Normalize_Zwnj_IsPreserved() =>
        PersianText.Normalize("می\u200Cشود").ShouldBe("می\u200Cشود");

    [Theory]
    [InlineData("09121234567")]
    [InlineData("9121234567")]
    [InlineData("+989121234567")]
    [InlineData("00989121234567")]
    [InlineData("۰۹۱۲ ۱۲۳ ۴۵۶۷")]
    [InlineData("\u200E0912-123-4567\u200F")]
    public void TryNormalize_SupportedFormats_GiveCanonicalMobile(string input)
    {
        MobileNumber.TryNormalize(input, out var mobile).ShouldBeTrue();
        mobile.ShouldBe("09121234567");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0912123456")]
    [InlineData("091212345678")]
    [InlineData("02112345678")]
    [InlineData("0912123456a")]
    [InlineData("+19121234567")]
    public void TryNormalize_InvalidNumber_Fails(string? input) =>
        MobileNumber.TryNormalize(input, out _).ShouldBeFalse();

    [Theory]
    [InlineData("  Sweet   Cakes!  ", "sweet-cakes")]
    [InlineData("كيك تولد", "کیک-تولد")]
    [InlineData("شیرینی\u200Cهای خانگی", "شیرینی\u200Cهای-خانگی")]
    [InlineData("کیک \u200C ۱۲ نفره", "کیک-12-نفره")]
    [InlineData("\u200C--a//b--\u200C", "a-b")]
    [InlineData("؟!", "")]
    public void Normalize_Slug_FollowsSlugRules(string input, string expected) =>
        Slug.Normalize(input).ShouldBe(expected);

    [Fact]
    public void Normalize_LongSlug_IsCutWithoutTrailingSeparator()
    {
        var slug = Slug.Normalize(new string('a', Slug.MaxLength - 1) + " bbb");

        slug.ShouldBe(new string('a', Slug.MaxLength - 1));
    }

    [Fact]
    public void ToPersian_Number_UsesPersianDigits() => FaDigits.ToPersian(1405).ShouldBe("۱۴۰۵");

    [Theory]
    [Trait("Feature", "F-FND-08")]
    [InlineData("call 09121234567 now", "call 0912***4567 now")]
    [InlineData("to +989121234567.", "to +98912***4567.")]
    [InlineData("۰۹۱۲۱۲۳۴۵۶۷", "۰۹۱۲***۴۵۶۷")]
    [InlineData("{\"Mobile\":\"09121234567\"}", "{\"Mobile\":\"0912***4567\"}")]
    [InlineData("id 0a9121234567bcd", "id 0a9121234567bcd")]
    public void MaskMobiles_Text_MasksOnlyMobileNumbers(string input, string expected) =>
        LogRedaction.MaskMobiles(input).ShouldBe(expected);
}
