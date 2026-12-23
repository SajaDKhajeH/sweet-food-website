using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Content.Services;
using Orak.Modules.Media.Services;

namespace Orak.IntegrationTests;

/// <summary>The contact button. What contact.js does was tried in a browser.</summary>
public sealed partial class ShopSiteTests
{
    [Fact]
    [Trait("Feature", "F-CNT-14")]
    public async Task ContactButton_WithoutAWayToReachTheShop_IsNotThere()
    {
        await SaveContact(null, i => i.SocialLinks[SocialNetwork.Aparat] = "shop");

        var html = await Html("/");

        html.ShouldNotContain("data-contact");
        html.ShouldNotContain("/js/contact.js");
    }

    [Fact]
    [Trait("Feature", "F-CNT-14")]
    public async Task ContactButton_WithOneWay_IsItsLogoAndLeadsThere()
    {
        await SaveContact(null, i => i.SocialLinks[SocialNetwork.Instagram] = "shop");

        var button = ContactButton(await Html("/shop"));

        button.ShouldContain("<div class=\"contact contact--instagram\" data-contact>");
        button.ShouldContain("href=\"https://instagram.com/shop\" rel=\"noopener\" aria-label=\"اینستاگرام\"");
        button.ShouldNotContain("<button");
        button.ShouldNotContain(" hidden");
    }

    [Fact]
    [Trait("Feature", "F-CNT-14")]
    public async Task ContactButton_WithMoreWays_HasOneNamedCircleForEach()
    {
        var before = await SaveContact(null, i => i.Mobile = "09121234567");
        ContactButton(await Html("/")).ShouldContain("href=\"tel:09121234567\" rel=\"noopener\" aria-label=\"تماس با ۰۹۱۲۱۲۳۴۵۶۷\"");

        await SaveContact(before, i =>
        {
            (i.Mobile, i.Phone, i.Email) = ("09121234567", "02112345678", "shop@example.com");
            i.SocialLinks[SocialNetwork.Instagram] = "shop";
            i.SocialLinks[SocialNetwork.Eitaa] = "shop";
        });

        // The change is seen at once, although the page was kept.
        var button = ContactButton(await Html("/"));
        button.ShouldContain("data-contact hidden>");
        button.ShouldContain("aria-expanded=\"false\" aria-controls=\"contact-choices\"");
        InOrder(
            button,
            "href=\"tel:09121234567\"",
            "href=\"tel:02112345678\"",
            "href=\"https://eitaa.com/shop\"",
            ">ایتا<",
            "href=\"https://instagram.com/shop\"",
            ">اینستاگرام<",
            "href=\"mailto:shop@example.com\"",
            ">ایمیل<");
        button.Split("<li>").Length.ShouldBe(6);
    }

    [Fact]
    [Trait("Feature", "F-CNT-18")]
    public async Task Footer_ShowsTheLogoOfEveryNetworkWithItsName()
    {
        await SaveContact(null, i =>
        {
            foreach (var network in Enum.GetValues<SocialNetwork>())
            {
                i.SocialLinks[network] = network == SocialNetwork.WhatsApp ? "09121234567" : "shop";
            }
        });

        var social = SocialLinks(await Html("/"));

        Regex.Count(social, "<li>").ShouldBe(6);
        Regex.Count(social, "<svg ").ShouldBe(6);
        social.ShouldContain("<a class=\"contact--telegram\" href=\"https://t.me/shop\" rel=\"noopener\" aria-label=\"تلگرام\"");
        social.ShouldContain("<a class=\"contact--aparat\" href=\"https://aparat.com/shop\" rel=\"noopener\" aria-label=\"آپارات\"");
    }

    [Fact]
    [Trait("Feature", "F-CNT-18")]
    public async Task IconOfTheOwner_ReplacesTheLogoInTheFooterAndTheContactButton()
    {
        var icon = await InTenant(s => s.GetRequiredService<IMediaService>()
            .UploadAsync("icon.png", new MemoryStream(TestImages.Png(64, 64)), Ct));
        var before = await SaveContact(null, i => i.SocialLinks[SocialNetwork.Eitaa] = "shop");
        (await Html("/")).ShouldNotContain($"/media/{icon:N}/");

        await SaveContact(before, i =>
        {
            i.SocialLinks[SocialNetwork.Eitaa] = "shop";
            i.SocialIcons[SocialNetwork.Eitaa] = icon;
        });

        var html = await Html("/");
        foreach (var part in new[] { SocialLinks(html), ContactButton(html) })
        {
            part.ShouldContain($"src=\"/media/{icon:N}/thumb\" alt=\"\"");
            part.ShouldContain("contact--own");
            part.ShouldContain("aria-label=\"ایتا\"");
            part.ShouldNotContain("<svg");
        }
    }

    private static string SocialLinks(string html)
    {
        var from = html.IndexOf("<ul class=\"site-footer__social\"", StringComparison.Ordinal);
        return html[from..html.IndexOf("</ul>", from, StringComparison.Ordinal)];
    }

    private static string ContactButton(string html)
    {
        var from = html.IndexOf("<div class=\"contact", html.IndexOf("</footer>", StringComparison.Ordinal), StringComparison.Ordinal);
        return html[from..html.IndexOf("/js/contact.js", from, StringComparison.Ordinal)];
    }

    /// <param name="before">What was saved last, if anything.</param>
    private Task<SiteSettingsInput> SaveContact(SiteSettingsInput? before, Action<SiteSettingsInput> change) =>
        InTenant(s =>
        {
            var input = new SiteSettingsInput { BusinessName = "Test shop", Version = before?.Version };
            change(input);
            return s.GetRequiredService<SiteSettingsService>().SaveAsync(input, Ct);
        });
}
