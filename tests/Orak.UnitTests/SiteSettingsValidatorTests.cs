using Orak.Modules.Content.Domain;
using Orak.Modules.Content.Services;
using Orak.SharedKernel.Tenancy;

namespace Orak.UnitTests;

[Trait("Feature", "F-CNT-01")]
public sealed class SiteSettingsValidatorTests
{
    private static SiteSettingsInput Input(Action<SiteSettingsInput>? change = null)
    {
        var input = new SiteSettingsInput { BusinessName = "Parche" };
        change?.Invoke(input);
        return input;
    }

    private static SiteSettingsValues Valid(Action<SiteSettingsInput> change) =>
        SiteSettingsValidator.Validate(Input(change)).Value;

    private static void ShouldFail(Action<SiteSettingsInput> change, string code, string field)
    {
        var error = SiteSettingsValidator.Validate(Input(change)).Error.ShouldNotBeNull();
        error.Code.ShouldBe($"content.site_settings.{code}");
        error.Details.ShouldNotBeNull()[SiteSettingsService.ErrorField].ShouldBe(field);
    }

    [Fact]
    public void Validate_OnlyAName_LeavesTheRestEmpty() =>
        Valid(i => i.Tagline = "  ").ShouldBe(
            new SiteSettingsValues("Parche", null, null, null, null, null, "{}", null, null, "{}", null, null));

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("\u200C\u200F")]
    [InlineData("***")]
    public void Validate_NameWithoutALetter_IsRefused(string? name) =>
        ShouldFail(i => i.BusinessName = name, "business_name_required", "BusinessName");

    [Fact]
    public void Validate_TextOverTheLimit_IsRefused()
    {
        Valid(i => i.Address = new string('a', 500)).Address.ShouldNotBeNull().Length.ShouldBe(500);
        ShouldFail(i => i.Address = new string('a', 501), "text_too_long", "Address");
        ShouldFail(i => i.BusinessName = new string('a', 201), "text_too_long", "BusinessName");
    }

    [Theory]
    [InlineData("021 1234 5678", "02112345678")]
    [InlineData("+98 (21) 1234-5678", "02112345678")]
    [InlineData("\u06F0\u06F2\u06F1\u06F1\u06F2\u06F3\u06F4\u06F5\u06F6\u06F7\u06F8", "02112345678")]
    [InlineData("1820", "1820")]
    public void Validate_Phone_IsStoredAsDigits(string typed, string stored) =>
        Valid(i => i.Phone = typed).Phone.ShouldBe(stored);

    [Theory]
    [InlineData("123")]
    [InlineData("phone")]
    [InlineData("021/12345678")]
    [InlineData("1234567890123456")]
    public void Validate_NotAPhone_IsRefused(string typed) => ShouldFail(i => i.Phone = typed, "phone_invalid", "Phone");

    [Fact]
    public void Validate_Mobiles_AreNormalizedOrRefused()
    {
        var values = Valid(i => (i.Mobile, i.NotificationMobile) = ("+98 912 123 4567", "9121234567"));

        values.Mobile.ShouldBe("09121234567");
        values.NotificationMobile.ShouldBe("09121234567");
        ShouldFail(i => i.Mobile = "02112345678", "mobile_invalid", "Mobile");
        ShouldFail(i => i.NotificationMobile = "0912", "mobile_invalid", "NotificationMobile");
    }

    [Theory]
    [InlineData("shop")]
    [InlineData("shop@")]
    [InlineData("Shop <shop@example.ir>")]
    [InlineData("a b@example.ir")]
    public void Validate_NotAnEmail_IsRefused(string typed)
    {
        ShouldFail(i => i.Email = typed, "email_invalid", "Email");
        ShouldFail(i => i.NotificationEmail = typed, "email_invalid", "NotificationEmail");
    }

    [Theory]
    [InlineData(SocialNetwork.Instagram, "@parche.shop", "https://instagram.com/parche.shop")]
    [InlineData(SocialNetwork.Instagram, "http://www.instagram.com/parche/?hl=fa", "https://instagram.com/parche")]
    [InlineData(SocialNetwork.Telegram, "telegram.me/parche", "https://t.me/parche")]
    [InlineData(SocialNetwork.Telegram, "https://t.me/+AbC_123", "https://t.me/+AbC_123")]
    [InlineData(SocialNetwork.Eitaa, "https://eitaa.com/joinchat/123Abc", "https://eitaa.com/joinchat/123Abc")]
    [InlineData(SocialNetwork.WhatsApp, "0912 123 4567", "https://wa.me/989121234567")]
    [InlineData(SocialNetwork.WhatsApp, "https://wa.me/989121234567", "https://wa.me/989121234567")]
    [InlineData(SocialNetwork.Rubika, "parche", "https://rubika.ir/parche")]
    [InlineData(SocialNetwork.Aparat, "https://www.aparat.com/parche", "https://aparat.com/parche")]
    public void Validate_SocialLink_BecomesOneAddress(SocialNetwork network, string typed, string stored) =>
        SiteSettingsJson.SocialLinks(Valid(i => i.SocialLinks[network] = typed).SocialLinksJson)
            .ShouldBe([new SocialLink(network, stored)]);

    [Fact]
    [Trait("Feature", "F-CNT-18")]
    public void Validate_OwnIcon_IsStoredOnlyBesideALink()
    {
        var icon = Guid.CreateVersion7();

        var values = Valid(i =>
        {
            i.SocialLinks[SocialNetwork.Eitaa] = "parche";
            i.SocialIcons[SocialNetwork.Eitaa] = icon;
            i.SocialLinks[SocialNetwork.Telegram] = "parche";
            i.SocialIcons[SocialNetwork.Telegram] = null;
            i.SocialIcons[SocialNetwork.Rubika] = icon;
        });

        values.SocialLinksJson.ShouldNotContain("Rubika");
        SiteSettingsJson.SocialLinks(values.SocialLinksJson).ShouldBe(
            [new(SocialNetwork.Telegram, "https://t.me/parche"), new(SocialNetwork.Eitaa, "https://eitaa.com/parche", icon)]);
    }

    [Theory]
    [InlineData(SocialNetwork.Instagram, "https://example.com/parche")]
    [InlineData(SocialNetwork.Instagram, "https://instagram.com.example.com/parche")]
    [InlineData(SocialNetwork.Instagram, "https://instagram.com@example.com/parche")]
    [InlineData(SocialNetwork.Instagram, "https://instagram.com/")]
    [InlineData(SocialNetwork.Instagram, "javascript://instagram.com/alert")]
    [InlineData(SocialNetwork.Instagram, "java script")]
    [InlineData(SocialNetwork.Telegram, "\"><script>")]
    [InlineData(SocialNetwork.WhatsApp, "parche")]
    [InlineData(SocialNetwork.WhatsApp, "02112345678")]
    public void Validate_SocialLinkElsewhere_IsRefused(SocialNetwork network, string typed) =>
        ShouldFail(i => i.SocialLinks[network] = typed, "social_link_invalid", network.ToString());

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("#1F4E5F")]
    public void Validate_ColourOfTheTheme_IsNotStored(string? color) =>
        Valid(i => i.PrimaryColor = color).ThemeTokensJson.ShouldBe("{}");

    [Fact]
    public void Validate_OwnColour_IsStoredInLowerCase() =>
        SiteSettingsJson.PrimaryColor(Valid(i => i.PrimaryColor = "#8A1C2B").ThemeTokensJson).ShouldBe("#8a1c2b");

    [Theory]
    [InlineData("red")]
    [InlineData("#fff")]
    [InlineData("#1234567")]
    [InlineData("#000000; } body { display: none")]
    public void Validate_NotAColour_IsRefused(string color) =>
        ShouldFail(i => i.PrimaryColor = color, "color_invalid", "PrimaryColor");

    // #767676 is the lightest grey that reaches 4.5:1 on white.
    [Fact]
    public void Validate_ColourTooLightOnWhite_IsRefused()
    {
        Valid(i => i.PrimaryColor = "#767676").ThemeTokensJson.ShouldContain("#767676");
        ShouldFail(i => i.PrimaryColor = "#777777", "color_unreadable", "PrimaryColor");
        ShouldFail(i => i.PrimaryColor = "#ffcc00", "color_unreadable", "PrimaryColor");
    }

    [Theory]
    [Trait("Feature", "F-CNT-24")]
    [InlineData("#000000", "#8a8a8a")]
    [InlineData("#1f4e5f", "#3c97b7")]
    [InlineData("#8a1c2b", "#e06475")]
    [InlineData("#00008b", "#7c7cff")]
    public void ColourInDark_KeepsItsHueAndIsReadable(string color, string expected) =>
        ThemeColor.ForDark(color).ShouldBe(expected);

    [Fact]
    public void DefaultColour_IsTheOneOfTheTheme()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root!.FullName, "OrakWebPlatform.sln")))
        {
            root = root.Parent;
        }

        var css = File.ReadAllText(Path.Combine(root.FullName, "src/Orak.Web.Public/wwwroot/themes/orak-base/theme.css"));
        css.ShouldContain($"--color-primary: {ThemeColor.DefaultFor(Vertical.FabricShop)};");
        css.ShouldContain($"--color-primary: {ThemeColor.ForDark(ThemeColor.DefaultFor(Vertical.FabricShop))};");
        css.ShouldContain($"--color-surface: {ThemeColor.DarkSurface};");

        File.ReadAllText(Path.Combine(root.FullName, "src/Orak.Web.Public/wwwroot/css/studio.css"))
            .ShouldContain($"--color-primary: {ThemeColor.DefaultFor(Vertical.Studio)};");
    }

    [Fact]
    public void ThemeColour_OfAStudio_IsNotStored()
    {
        var input = Input(i => i.PrimaryColor = ThemeColor.DefaultFor(Vertical.Studio));

        SiteSettingsValidator.Validate(input, ThemeColor.DefaultFor(Vertical.Studio)).Value.ThemeTokensJson.ShouldBe("{}");
        SiteSettingsValidator.Validate(input).Value.ThemeTokensJson.ShouldNotBe("{}");
    }
}
