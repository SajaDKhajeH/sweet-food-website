using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Content.Services;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Publishing;

namespace Orak.IntegrationTests;

/// <summary>What stands where on the pages of the shop.</summary>
public sealed partial class ShopSiteTests
{
    [Fact]
    [Trait("Feature", "F-SHP-17")]
    public async Task Home_ShowsWhatCanBeBoughtOnceAndInWholeRows()
    {
        var category = await AddCategory("Curtain");
        for (var i = 1; i <= 5; i++)
        {
            await AddProduct(category, $"New-{i}");
            site.Clock.Advance(TimeSpan.FromSeconds(1));
        }

        for (var i = 1; i <= 5; i++)
        {
            await AddProduct(category, $"Star-{i}", p => p.IsFeatured = true);
            site.Clock.Advance(TimeSpan.FromSeconds(1));
        }

        await AddProduct(category, "Gone", p => (p.IsFeatured, p.Variants[0].Stock) = (true, "0.5"));

        var html = await Html("/");

        var newest = html.IndexOf("تازه‌ترین محصولات", StringComparison.Ordinal);
        Names(html[..newest]).ShouldBe(["star-5", "star-4", "star-3", "star-2"]);
        Names(html[newest..]).ShouldBe(["star-1", "new-5", "new-4", "new-3"]);

        static IEnumerable<string> Names(string part) => Card().Matches(part).Select(m => m.Groups["href"].Value["/shop/p/".Length..]);
    }

    [Fact]
    [Trait("Feature", "F-SHP-17")]
    public async Task Home_OfAShopThatIsSoldOut_StillShowsTheShop()
    {
        await AddProduct(await AddCategory("Curtain"), "Gone", p => p.Variants[0].Stock = "0");

        var html = await Html("/");

        html.ShouldNotContain("به‌زودی");
        html.ShouldContain("/shop/c/curtain");
        html.ShouldNotContain("/shop/p/gone");
        html.ShouldNotContain("تازه‌ترین محصولات");
    }

    [Fact]
    [Trait("Feature", "F-SHP-17")]
    public async Task Home_PromisesOnlyWhatIsTrueOfTheShop()
    {
        await AddProduct(await AddCategory("Curtain"), "Velvet");
        await AddShipping("Slow post", isActive: true);
        await AddShipping("Pigeon", isActive: false);
        foreach (var never in new[] { "ارسال با", "پرداخت آنلاین", "خرید در سه قدم", "شرایط بازگشت", "راهنما", "سؤالی دارید" })
        {
            (await Html("/")).ShouldNotContain(never);
        }

        await EnableOrdering();
        await SaveSettings();
        foreach (var (title, slug) in new[] { ("Sending back", "returns"), ("How much to buy", "how-much") })
        {
            await InTenant(s => s.GetRequiredService<StorePageService>().SaveAsync(
                null, new StorePageInput { Title = title, Slug = slug, BodyHtml = "x", Status = PublishStatus.Published }, Ct));
        }

        var html = await Html("/");
        var main = html[html.IndexOf("<main", StringComparison.Ordinal)..html.IndexOf("</main>", StringComparison.Ordinal)];
        InOrder(
            main,
            "خرید در سه قدم",
            "ارسال با Slow post<",
            "پرداخت آنلاین",
            "href=\"/p/returns\"",
            "تازه‌ترین محصولات",
            "href=\"/p/how-much\"",
            "href=\"tel:09121234567\"");
        main.ShouldNotContain("Pigeon");
        Regex.Count(main, "/p/returns").ShouldBe(1);
        main.ShouldNotContain("نماد اعتماد");
    }

    [Fact]
    [Trait("Feature", "F-SHP-17")]
    public async Task Card_ShowsFiveColoursAndCountsTheRest()
    {
        var category = await AddCategory("Curtain");
        await AddProduct(category, "Velvet", p => p.Variants =
        [
            .. Enumerable.Range(1, 8).Select(i => new ShopProductVariantInput { ColorName = $"C{i}", ColorHex = $"#00000{i}", Stock = "5" }),
            new() { ColorName = "Hidden", ColorHex = "#abcdef", Stock = "5", IsActive = false },
        ]);

        var html = await Html("/shop");

        var card = WebUtility.HtmlDecode(html[Card().Match(html).Index..]);
        Regex.Matches(card, "fill=\"#00000([0-9])\"").Select(m => m.Groups[1].Value).ShouldBe(["1", "2", "3", "4", "5"]);
        card.ShouldContain("+۳");
        card.ShouldContain("۸ رنگ");
        card.ShouldNotContain("#abcdef");
    }

    [Fact]
    [Trait("Feature", "F-SHP-17")]
    public async Task Header_LeadsToEveryCategoryWithoutTheScript()
    {
        await AddProduct(await AddCategory("Curtain"), "Velvet");
        await AddCategory("Draft", PublishStatus.Draft);

        var html = await Html("/shop/c/curtain");

        var header = html[..html.IndexOf("</header>", StringComparison.Ordinal)];
        header.ShouldContain("<details class=\"menu\">");
        Regex.Count(header, "<a href=\"/shop/c/curtain\" aria-current=\"page\">Curtain</a>").ShouldBe(2);
        header.ShouldNotContain("Draft");
        (await Html("/")).ShouldNotContain("aria-current");
    }

    [Fact]
    [Trait("Feature", "F-SHP-17")]
    public async Task Product_IsInTheOrderOfABuyer()
    {
        await EnableOrdering();
        await AddShipping("Slow post", isActive: true);
        await SaveSettings();
        var (cover, blue) = (await AddImage(), await AddImage());
        await AddProduct(await AddCategory("Curtain"), "Velvet", p =>
        {
            (p.ShortDescription, p.WidthCm, p.DescriptionHtml) = ("Soft and heavy", "280", "<p>Long text</p>");
            p.ImageIds = [cover];
            p.Variants = [new() { ColorName = "Blue", Stock = "10", ImageMediaId = blue }];
        });

        var html = await Html("/shop/p/velvet");

        var main = html[html.IndexOf("<main", StringComparison.Ordinal)..];
        InOrder(
            main,
            $"href=\"/media/{cover:N}/lg\"",
            "عکس ۱ از ۲",
            $"href=\"/media/{blue:N}/lg\"",
            "عکس ۲ از ۲",
            "href=\"#picture-2\"",
            "Velvet</h1>",
            "۱۸۵٬۰۰۰ تومان / متر",
            "id=\"colors\"",
            "id=\"quantity\"",
            "data-buy-button",
            "ارسال با Slow post",
            "Soft and heavy",
            "۲۸۰ سانتی‌متر",
            "href=\"tel:",
            "Long text");

        // The browser of a phone would take the largest one.
        main.ShouldContain($"<source media=\"(max-width: 47.99rem)\" srcset=\"/media/{cover:N}/md\">");
    }

    private static void InOrder(string html, params string[] parts)
    {
        var from = 0;
        foreach (var part in parts)
        {
            var at = html.IndexOf(part, from, StringComparison.Ordinal);
            at.ShouldBeGreaterThanOrEqualTo(0, part);
            from = at + part.Length;
        }
    }

    private Task<Guid> AddShipping(string name, bool isActive) => InTenant(s => s.GetRequiredService<ShippingMethodService>()
        .SaveAsync(null, new ShippingMethodInput { Name = name, PriceToman = "50000", IsActive = isActive }, Ct));

    [Fact]
    [Trait("Feature", "F-SHP-41")]
    public async Task Footer_HasAColumnOnlyForWhatTheShopHas()
    {
        for (var i = 1; i <= 8; i++)
        {
            await AddCategory($"Kind {i}");
        }

        var bare = await Footer();
        bare.ShouldContain("href=\"/shop\"");
        Regex.Count(bare, "href=\"/shop/c/").ShouldBe(6);
        bare.ShouldNotContain("footer-contact");
        bare.ShouldContain("© ");

        await InTenant(s => s.GetRequiredService<SiteSettingsService>().SaveAsync(
            new SiteSettingsInput { BusinessName = "Test shop", Phone = "02112345678", Email = "info@example.ir" }, Ct));

        var full = await Footer();
        full.ShouldContain("<a href=\"tel:02112345678\">");
        full.ShouldContain("<bdi dir=\"ltr\">۰۲۱۱۲۳۴۵۶۷۸</bdi>");
        full.ShouldContain("<a href=\"mailto:info@example.ir\">");
        full.ShouldNotContain("site-footer__social");
        foreach (Match label in Regex.Matches(full, "aria-labelledby=\"([^\"]+)\""))
        {
            full.ShouldContain($"<h2 id=\"{label.Groups[1].Value}\">");
        }

        async Task<string> Footer()
        {
            var html = await Html("/shop");
            return html[html.IndexOf("<footer", StringComparison.Ordinal)..];
        }
    }
}
