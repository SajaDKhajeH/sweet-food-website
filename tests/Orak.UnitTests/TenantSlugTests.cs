using Orak.Modules.Platform.Domain;

namespace Orak.UnitTests;

[Trait("Feature", "F-PLT-01")]
public sealed class TenantSlugTests
{
    public static TheoryData<string> ReservedWords() =>
    [
        "www", "cms", "admin", "api", "app", "static", "media", "cdn",
        "mail", "ftp", "status", "docs", "help", "support", "orak",
    ];

    [Theory]
    [InlineData("a")]
    [InlineData("7")]
    [InlineData("sweet-bakery")]
    [InlineData("bakery2")]
    [InlineData("a--b")]
    [InlineData("cms-shop")]
    public void Validate_DnsLabel_ReturnsIt(string slug) => TenantSlug.Validate(slug).Value.ShouldBe(slug);

    [Theory]
    [InlineData("Sweet-Bakery", "sweet-bakery")]
    [InlineData("  bakery  ", "bakery")]
    [InlineData("Nan\u06F1\u06F2", "nan12")]
    [InlineData("nan\u0661\u0662", "nan12")]
    public void Validate_UpperCaseSpacesAndPersianDigits_AreNormalized(string input, string expected) =>
        TenantSlug.Validate(input).Value.ShouldBe(expected);

    [Theory]
    [MemberData(nameof(ReservedWords))]
    public void Validate_ReservedWordInAnyCase_IsRefused(string word)
    {
        foreach (var spelling in new[] { word, word.ToUpperInvariant(), char.ToUpperInvariant(word[0]) + word[1..] })
        {
            TenantSlug.Validate(spelling).Error.ShouldNotBeNull().Code.ShouldBe("platform.tenant.slug_reserved");
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-bakery")]
    [InlineData("bakery-")]
    [InlineData("-")]
    [InlineData("sweet_bakery")]
    [InlineData("sweet.bakery")]
    [InlineData("sweet bakery")]
    [InlineData("sweet\nbakery")]
    [InlineData("\u0646\u0627\u0646\u0648\u0627\u06CC\u06CC")]
    [InlineData("nan\u200Cshop")]
    [InlineData("xn--bakery")]
    [InlineData("XN--bakery")]
    public void Validate_NotAUsableDnsLabel_IsRefused(string? input) =>
        TenantSlug.Validate(input).Error.ShouldNotBeNull().Code.ShouldBe("platform.tenant.slug_invalid");

    [Fact]
    public void Validate_Length_AllowsSixtyThreeAndRefusesSixtyFour()
    {
        TenantSlug.Validate(new string('a', 63)).IsSuccess.ShouldBeTrue();
        TenantSlug.Validate(new string('a', 64)).Error.ShouldNotBeNull().Code.ShouldBe("platform.tenant.slug_invalid");
    }
}
