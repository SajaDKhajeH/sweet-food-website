using System.Net;
using System.Text.RegularExpressions;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

public sealed partial class ShopSiteTests
{
    [Theory]
    [Trait("Feature", "F-SHP-15")]
    [InlineData("مخمل")]
    [InlineData("  مخمل   رویال ")]
    [InlineData("رویال مخمل")]
    [InlineData("مخملي")] // Arabic yeh
    [InlineData("پلی استر")]
    [InlineData("پلی‌استر")]
    [InlineData("پلیاستر")]
    [InlineData("پلی-استر")]
    [InlineData("اکریلیك")] // Arabic kaf, plain alef
    [InlineData("آکریلیک")]
    [InlineData("کد ۲۵")]
    [InlineData("کد 25")]
    [InlineData("کد ٢٥")]
    [InlineData("silk")]
    public async Task Search_FindsANameHoweverItIsTyped(string typed)
    {
        var category = await AddCategory("Curtain");
        await AddProduct(category, "مخملی رویال پلی‌استر آکریلیک کد ۲۵ Silk", p => p.Slug = "wanted");
        await AddProduct(category, "کتان ساده", p => p.Slug = "other");

        Found(await Html($"/shop?q={Uri.EscapeDataString(typed)}")).ShouldBe(["wanted"]);
    }

    [Theory]
    [Trait("Feature", "F-SHP-15")]
    [InlineData("%")]
    [InlineData("_")]
    [InlineData("[a-z]")]
    [InlineData("' OR 1=1 --")]
    public async Task Search_TakesSignsForSigns(string typed)
    {
        await AddProduct(await AddCategory("Curtain"), "Velvet 100% [x_y] ' b", p => p.Slug = "velvet");
        await AddProduct(await AddCategory("Other"), "Linen", p => p.Slug = "linen");

        var found = Found(await Html($"/shop?q={Uri.EscapeDataString("Velvet " + typed)}"));

        // A sign alone says nothing, so it neither finds nor hides; it never acts as a wildcard.
        found.ShouldBeSubsetOf(["velvet"]);
    }

    [Fact]
    [Trait("Feature", "F-SHP-15")]
    public async Task Search_ShowsWhatWasTypedAsText()
    {
        await AddProduct(await AddCategory("Curtain"), "Velvet");

        var html = await Html($"/shop?q={Uri.EscapeDataString("<b>\"x")}");

        html.ShouldNotContain("<b>");
        html.ShouldContain("محصولی با این مشخصات پیدا نشد.");
        html.ShouldContain("value=\"&lt;b&gt;&quot;x\"");
        html.ShouldContain("content=\"noindex\"");
        html.ShouldNotContain("rel=\"canonical\"");
        (await Html("/shop?q=&min=&category=")).ShouldNotContain("noindex");
        (await Html("/shop/p/velvet?q=secret")).ShouldNotContain("secret");
        (await Html("/shop/p/velvet")).ShouldContain("role=\"search\"");
        (await Status($"/shop?q={new string('x', 3000)}")).ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    [Trait("Feature", "F-SHP-15")]
    public async Task Filters_NarrowTheListAndWorkTogether()
    {
        var (curtain, dress) = (await AddCategory("Curtain"), await AddCategory("Dress"));
        await AddProduct(curtain, "a", p =>
        {
            (p.PriceToman, p.Composition) = ("100000", "۸۰٪ پنبه، ۲۰٪ پلی‌استر");
            p.Variants = [new() { ColorName = "آبی", ColorHex = "#0000ff", Stock = "0" }, new() { ColorName = "قرمز", Stock = "10" }];
        });
        await AddProduct(dress, "b", p =>
        {
            (p.PriceToman, p.Composition) = ("200000", "۱۰۰٪ پنبه");
            p.Variants = [new() { ColorName = "ابی", Stock = "10" }];
        });
        await AddProduct(dress, "c", p =>
        {
            (p.PriceToman, p.Composition) = ("300000", "پلی استر");
            p.Variants = [new() { ColorName = "سبز", Stock = "0" }, new() { ColorName = "Inactive", Stock = "5", IsActive = false }];
        });
        await AddProduct(dress, "hidden", p =>
        {
            p.Status = PublishStatus.Draft;
            p.Composition = "Secret";
            p.Variants = [new() { ColorName = "Unseen", Stock = "5" }];
        });

        async Task Expect(string query, params string[] slugs) =>
            Found(await Html($"/shop?{query}")).ShouldBe(slugs, ignoreOrder: true, customMessage: query);
        static string E(string text) => Uri.EscapeDataString(text);

        await Expect("category=dress", "b", "c");
        await Expect($"color={E("آبی")}", "a", "b");
        await Expect($"color={E("آبی")}&available=1", "b");
        await Expect("color=blue", "a", "b");
        await Expect($"color={E("سبز")}&color={E("قرمز")}", "a", "c");
        await Expect("available=1", "a", "b");
        await Expect($"material={E("پنبه")}", "a", "b");
        await Expect($"material={E("پلی‌استر")}", "a", "c");
        await Expect($"material={E("پنبه")}&color={E("قرمز")}&min=1", "a");
        await Expect($"min={E("۲۰۰٬۰۰۰")}", "b", "c");
        await Expect("min=100000&max=200000", "a", "b");
        await Expect("min=200000&max=100000", "a", "b");
        await Expect("max=99999");
        await Expect("min=99999999999999999999");
        await Expect("color=Inactive");
        await Expect("color=none&material=none");
        Found(await Html($"/shop/c/dress?color={E("آبی")}&category=curtain")).ShouldBe(["b"]);
        (await Status("/shop?category=none")).ShouldBe(HttpStatusCode.NotFound);

        // One choice for both spellings, nothing of what is not shown.
        var html = await Html("/shop");
        Regex.Count(html, "name=\"color\"").ShouldBe(3);
        Regex.Count(html, "name=\"material\"").ShouldBe(2);
        html.ShouldContain("name=\"color\" value=\"blue\"");
        foreach (var hidden in new[] { "Inactive", "Unseen", "Secret" })
        {
            html.ShouldNotContain(hidden);
        }

        var wrong = await Html("/shop?min=cheap");
        wrong.ShouldContain("قیمت را فقط با عدد بنویسید.");
        wrong.ShouldContain("value=\"cheap\"");
        Found(wrong).Count.ShouldBe(3);

        var (other, _) = await AddTenant(Vertical.FabricShop);
        var foreign = await _client.GetStringAsync($"{other}/shop?color={E("آبی")}", Ct);
        foreign.ShouldNotContain("class=\"card\"");
        foreign.ShouldNotContain("name=\"color\"");
    }

    [Fact]
    [Trait("Feature", "F-SHP-15")]
    public async Task Filters_AreKeptByOrderAndPages()
    {
        var category = await AddCategory("Curtain");
        for (var i = 0; i <= ShopCatalogReader.PageSize; i++)
        {
            await AddProduct(category, $"Fabric {i}", p => p.Variants = [new() { ColorName = "قرمز و آبی", Stock = "5" }]);
        }

        await AddProduct(category, "Other");
        var color = Uri.EscapeDataString("قرمز و آبی");

        var html = await Html($"/shop?color={color}&q=fabric");

        html.ShouldContain($"href=\"/shop?q=fabric&amp;color={color}&amp;page=2\"");
        html.ShouldContain($"href=\"/shop?q=fabric&amp;color={color}&amp;sort=price\"");
        html.ShouldContain("<input type=\"hidden\" name=\"q\" value=\"fabric\">");
        Found(await Html($"/shop?q=fabric&color={color}&page=2")).Count.ShouldBe(1);
        (await Status($"/shop?q=fabric&color={color}&page=3")).ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [Trait("Feature", "F-SHP-18")]
    [InlineData("پنبه", "name", "text")]
    [InlineData("مانتو", "text")]
    [InlineData("مانتوي", "text")] // Arabic yeh
    [InlineData("مجلسی", "category")]
    [InlineData("ابی", "text")] // The colour, with a plain alef
    [InlineData("سرمهای", "text")] // Without the half-space
    [InlineData("پنبه مانتو سرمه‌ای", "text")]
    [InlineData("پنبه مجلسی")]
    [InlineData("پنهان")]
    [InlineData("a b c d e f g h i j")]
    public async Task Search_LooksInAllThatABuyerCanRead_NamesFirst(string typed, params string[] slugs)
    {
        var plain = await AddCategory("ساده");
        await AddProduct(plain, "پنبه ساده", p => p.Slug = "name");
        site.Clock.Advance(TimeSpan.FromSeconds(1));
        await AddProduct(plain, "x", p =>
        {
            (p.Slug, p.Composition, p.UsageText) = ("text", "۸۰٪ پنبه، ۲۰٪ پلی‌استر", "شومیز، مانتویی");
            p.Variants =
            [
                new() { ColorName = "آبی", Stock = "5" }, new() { ColorName = "سرمه‌ای", Stock = "0" },
                new() { ColorName = "پنهان", Stock = "5", IsActive = false },
            ];
        });
        await AddProduct(await AddCategory("مجلسی"), "y", p => p.Slug = "category");

        Found(await Html($"/shop?q={Uri.EscapeDataString(typed)}")).ShouldBe(slugs);
    }

    [Fact]
    [Trait("Feature", "F-SHP-18")]
    public async Task Usages_AreAFilterAndAWayInFromTheHomePage()
    {
        var category = await AddCategory("Curtain");
        await AddProduct(category, "a", p => p.UsageText = "مانتو، شومیز، پرده");
        await AddProduct(category, "b", p => p.UsageText = "شومیز، مانتو");
        await AddProduct(category, "c", p => p.UsageText = "پرده، پيراهن مردانه و زنانه");
        await AddProduct(category, "gone", p => (p.UsageText, p.Variants[0].Stock) = ("کوسن، مانتو", "0"));
        await AddProduct(category, "gone too", p => (p.UsageText, p.Variants[0].Stock) = ("کوسن", "0"));

        Found(await Html($"/shop?usage={Uri.EscapeDataString("مانتو")}")).ShouldBe(["a", "b", "gone"], ignoreOrder: true);
        Found(await Html($"/shop?usage={Uri.EscapeDataString("مانتو")}&available=1")).ShouldBe(["a", "b"], ignoreOrder: true);
        Found(await Html($"/shop?usage={Uri.EscapeDataString("پرده")}&usage={Uri.EscapeDataString("کوسن")}&q=gone"))
            .ShouldBe(["gone", "gone-too"], ignoreOrder: true);
        (await Html($"/shop?usage={Uri.EscapeDataString("مانتو")}")).ShouldContain("content=\"noindex\"");

        // The most frequent first; "and" is no separator.
        var list = await Html("/shop");
        Regex.Matches(list, "name=\"usage\" value=\"([^\"]+)\"").Select(m => m.Groups[1].Value).Take(1).ShouldBe(["مانتو"]);
        list.ShouldContain("value=\"پیراهن مردانه و زنانه\"");

        // Only what can be bought in more than one fabric.
        var home = await Html("/");
        home.ShouldContain("برای چه می‌خواهید؟");
        Regex.Matches(home, "href=\"/shop\\?usage=([^\"]+)\"").Select(m => Uri.UnescapeDataString(m.Groups[1].Value))
            .ShouldBe(["پرده", "شومیز", "مانتو"], ignoreOrder: true);
    }

    [Fact]
    [Trait("Feature", "F-SHP-18")]
    public async Task ActiveFilters_CanBeTakenAwayOneByOne()
    {
        await AddProduct(await AddCategory("Curtain"), "Velvet", p => p.Variants = [new() { ColorName = "Moss", ColorHex = "#3f7a4f", Stock = "5" }]);

        var html = await Html("/shop?q=velvet&category=curtain&color=green&color=Moss&min=1000&max=900000&available=1&sort=price");

        Found(html).ShouldBe(["velvet"]);
        foreach (var (text, without) in new[]
        {
            ("جستجو: velvet", "category=curtain&color=green&color=Moss&min=1000&max=900000&available=1&sort=price"),
            ("Curtain", "q=velvet&color=green&color=Moss&min=1000&max=900000&available=1&sort=price"),
            ("سبز", "q=velvet&category=curtain&color=Moss&min=1000&max=900000&available=1&sort=price"),
            ("Moss", "q=velvet&category=curtain&color=green&min=1000&max=900000&available=1&sort=price"),
            ("از ۱٬۰۰۰ تا ۹۰۰٬۰۰۰ تومان", "q=velvet&category=curtain&color=green&color=Moss&available=1&sort=price"),
            ("فقط کالاهای موجود", "q=velvet&category=curtain&color=green&color=Moss&min=1000&max=900000&sort=price"),
        })
        {
            html.ShouldContain($"<a href=\"/shop?{WebUtility.HtmlEncode(without)}\" rel=\"nofollow\" aria-label=\"حذف فیلتر {text}\">");
        }

        html.ShouldContain("href=\"/shop\">حذف همه</a>");
        (await Html("/shop")).ShouldNotContain("حذف فیلتر");
    }

    [Fact]
    [Trait("Feature", "F-SHP-18")]
    public async Task List_SaysHowManyThereAreAndHowTheyAreSorted()
    {
        await AddProduct(await AddCategory("Curtain"), "Velvet");

        foreach (var (path, order) in new[] { ("/shop", "جدیدترین"), ("/shop/c/curtain", "پیشنهاد فروشگاه"), ("/shop?q=velvet", "مرتبط‌ترین") })
        {
            var html = await Html(path);
            html.ShouldContain("۱ محصول</p>", customMessage: path);
            Chosen(html).ShouldBe(order, path);
        }
    }

    [Fact]
    [Trait("Feature", "F-SHP-18")]
    public async Task NothingFound_OffersWaysOn()
    {
        await AddProduct(await AddCategory("Curtain"), "Velvet");
        await SaveSettings();

        var html = await Html("/shop?q=silk&available=1");

        var main = html[html.IndexOf("<main", StringComparison.Ordinal)..];
        InOrder(
            main,
            "href=\"/shop?available=1\"",
            "href=\"/shop?q=silk\"",
            "محصولی با این مشخصات پیدا نشد.",
            "یکی از فیلترهای بالا را بردارید",
            "href=\"/shop/c/curtain\"",
            "href=\"tel:09121234567\"");
    }

    [Fact]
    [Trait("Feature", "F-SHP-18")]
    public async Task Materials_AreThoseOfFabrics()
    {
        var category = await AddCategory("Curtain");
        await AddProduct(category, "Velvet", p => p.Composition = "پنبه");
        await AddProduct(category, "Scissors", p =>
            (p.Composition, p.SaleUnit, p.MinQuantity, p.QuantityStep) = ("فولاد", SaleUnit.Piece, "1", "1"));

        var html = await Html("/shop");

        Regex.Matches(html, "name=\"material\" value=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ShouldBe(["پنبه"]);
        Found(await Html($"/shop?q={Uri.EscapeDataString("فولاد")}")).ShouldBe(["scissors"]);
    }

    [Fact]
    [Trait("Feature", "F-SHP-18")]
    public async Task Choices_BeyondTheFirstAreOneStepAwayWithoutTheScript()
    {
        var category = await AddCategory("Curtain");
        await AddProduct(category, "Velvet", p => p.Variants =
            [.. Enumerable.Range(10, 11).Select(i => new ShopProductVariantInput { ColorName = $"C{i}", Stock = "5" })]);

        var html = await Html("/shop");

        InOrder(html, "value=\"C17\"", "<details class=\"filters__more\">", "رنگ‌های بیشتر", "value=\"C18\"", "value=\"C20\"");
        (await Html("/shop?color=C10")).ShouldContain("<details class=\"filters__more\">");
        (await Html("/shop?color=C20")).ShouldContain("<details class=\"filters__more\" open=\"open\">");
    }

    [Fact]
    [Trait("Feature", "F-SHP-18")]
    public async Task Search_TakesTheSameNumberOfQueriesForManyProducts()
    {
        var category = await AddCategory("Curtain");
        async Task Add(string name) => await AddProduct(category, name, p =>
        {
            (p.Composition, p.UsageText) = ($"cotton, {name}", $"coat, {name}");
            p.Variants = [new() { ColorName = $"red {name}", ColorHex = "#b3202c", Stock = "5" }];
        });
        await Add("one");
        const string Path = "/shop?q=cotton+coat+red&usage=coat&material=cotton&color=red&available=1&min=1&category=curtain";
        var few = await Queries(Path);

        for (var i = 0; i < 10; i++)
        {
            await Add($"more-{i}");
        }

        (await Queries(Path)).ShouldBe(few);
        few.ShouldBeLessThanOrEqualTo(14);
        Found(await Html(Path)).Count.ShouldBe(11);
    }

    private static List<string> Found(string html) =>
        [.. Card().Matches(html).Select(m => m.Groups["href"].Value["/shop/p/".Length..])];
}
