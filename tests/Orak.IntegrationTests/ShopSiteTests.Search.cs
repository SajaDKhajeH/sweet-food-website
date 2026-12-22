using System.Net;
using System.Text.RegularExpressions;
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
        html.ShouldContain("fill=\"#0000ff\"");
        foreach (var hidden in new[] { "Inactive", "Unseen", "Secret" })
        {
            html.ShouldNotContain(hidden);
        }

        var wrong = await Html("/shop?min=cheap");
        wrong.ShouldContain("قیمت را فقط با عدد بنویسید.");
        wrong.ShouldContain("value=\"cheap\"");
        Found(wrong).Count.ShouldBe(3);

        var (other, _) = await AddTenant(Vertical.Shop);
        var foreign = await site.Client.GetStringAsync($"{other}/shop?color={E("آبی")}", Ct);
        foreign.ShouldNotContain("class=\"card\"");
        foreign.ShouldNotContain("#0000ff");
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

    private static List<string> Found(string html) =>
        [.. Card().Matches(html).Select(m => m.Groups["href"].Value["/shop/p/".Length..])];
}
