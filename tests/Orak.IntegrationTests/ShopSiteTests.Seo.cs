using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Content.Services;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests;

/// <summary>What only search engines read.</summary>
public sealed partial class ShopSiteTests
{
    [Fact]
    [Trait("Feature", "F-SEO-03")]
    public async Task Sitemap_ListsWhatVisitorsCanSeeAndNothingElse()
    {
        var category = await AddCategory("Curtain");
        await AddCategory("Hidden", PublishStatus.Draft);
        await AddProduct(category, "مخمل");
        await AddProduct(category, "Draft", p => p.Status = PublishStatus.Draft);
        foreach (var (title, status) in new[] { ("Guide", PublishStatus.Published), ("Secret", PublishStatus.Draft) })
        {
            await InTenant(s => s.GetRequiredService<StorePageService>()
                .SaveAsync(null, new StorePageInput { Title = title, BodyHtml = "x", ShowInFooter = false, Status = status }, Ct));
        }

        var response = await _client.GetAsync(_address + "/sitemap.xml", Ct);

        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/xml");
        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var urls = XDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).Root.ShouldNotBeNull().Elements(ns + "url").ToList();
        urls.Select(u => u.Element(ns + "loc")!.Value).ShouldBe(
        [
            $"{_address}/", $"{_address}/shop", $"{_address}/shop/c/curtain",
            $"{_address}/shop/p/{Uri.EscapeDataString("مخمل")}", $"{_address}/p/guide",
        ]);
        urls.Count(u => Regex.IsMatch(u.Element(ns + "lastmod")?.Value ?? string.Empty, @"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$")).ShouldBe(3);
        foreach (var url in urls)
        {
            (await _client.GetAsync(url.Element(ns + "loc")!.Value, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }
    }

    [Fact]
    [Trait("Feature", "F-SEO-03")]
    public async Task Sitemap_TakesTheSameNumberOfQueriesForManyProducts()
    {
        var category = await AddCategory("Curtain");
        await AddProduct(category, "one");
        var few = await Queries("/sitemap.xml");
        for (var i = 0; i < 30; i++)
        {
            await AddProduct(category, $"more-{i}");
        }

        (await Queries("/sitemap.xml")).ShouldBe(few);
        Regex.Count(await Html("/sitemap.xml"), "/shop/p/").ShouldBe(31);
    }

    [Fact]
    [Trait("Feature", "F-SEO-03")]
    public async Task Robots_NamesTheSitemapOnceTheSiteIsOpen()
    {
        var robots = await Html("/robots.txt");
        robots.ShouldContain($"Sitemap: {_address}/sitemap.xml\n");
        robots.ShouldNotContain("Disallow: /\n");

        (_address, _tenant) = await AddTenant(Vertical.FabricShop, TenantStatus.PendingSetup);
        (await Html("/robots.txt")).ShouldBe("User-agent: *\nDisallow: /\n");
        (await Status("/sitemap.xml")).ShouldBe(HttpStatusCode.NotFound);

        (_address, _tenant) = await AddTenant(Vertical.Bakery);
        Regex.Count(await Html("/sitemap.xml"), "<loc>").ShouldBe(1);
    }

    [Fact]
    [Trait("Feature", "F-SEO-04")]
    [Trait("Feature", "F-SHP-13")]
    public async Task ProductData_SaysWhatThePageSays()
    {
        var category = await AddCategory("Curtain");
        var cover = await AddImage();
        await AddProduct(category, "مخمل </script><b>", p =>
        {
            (p.Slug, p.ShortDescription, p.Composition) = ("velvet", "Soft & \"heavy\"", "Polyester");
            p.ImageIds = [cover];
        });

        var html = await Html("/shop/p/velvet");

        html.ShouldContain("۱۸۵٬۰۰۰ تومان / متر");
        // Two of data and four of files; none more came from the name.
        Regex.Count(html, "</script>").ShouldBe(6);
        var data = Data(html);
        var product = data[0];
        Text(product, "@type").ShouldBe("Product");
        Text(product, "name").ShouldBe("مخمل </script><b>");
        Text(product, "description").ShouldBe("Soft & \"heavy\"");
        Text(product, "material").ShouldBe("Polyester");
        product.GetProperty("image")[0].GetString().ShouldBe($"{_address}/media/{cover:N}/lg");
        var offer = product.GetProperty("offers");
        offer.GetProperty("price").GetDecimal().ShouldBe(1_850_000);
        Text(offer, "priceCurrency").ShouldBe("IRR");
        Text(offer, "availability").ShouldBe("https://schema.org/InStock");
        Text(offer, "url").ShouldBe($"{_address}/shop/p/velvet");
        offer.GetProperty("priceSpecification").GetProperty("referenceQuantity").GetProperty("unitCode").GetString().ShouldBe("MTR");

        Text(data[1], "@type").ShouldBe("BreadcrumbList");
        data[1].GetProperty("itemListElement").EnumerateArray().Select(s => s.GetProperty("item").GetString()).ShouldBe(
            [$"{_address}/shop", $"{_address}/shop/c/curtain", $"{_address}/shop/p/velvet"]);
        Text(Data(await Html("/shop/c/curtain")).ShouldHaveSingleItem(), "@type").ShouldBe("BreadcrumbList");
    }

    [Fact]
    [Trait("Feature", "F-SEO-04")]
    public async Task ProductData_LeavesOutWhatNobodyEntered()
    {
        await AddProduct(await AddCategory("Curtain"), "Pin", p =>
        {
            (p.SaleUnit, p.QuantityStep) = (SaleUnit.Piece, "1");
            p.Variants[0].Stock = "0";
        });

        var product = Data(await Html("/shop/p/pin"))[0];

        product.EnumerateObject().Select(p => p.Name).ShouldBe(["@context", "@type", "name", "url", "category", "offers"]);
        Text(product.GetProperty("offers"), "availability").ShouldBe("https://schema.org/OutOfStock");
        product.GetProperty("offers").TryGetProperty("priceSpecification", out _).ShouldBeFalse();
    }

    [Fact]
    [Trait("Feature", "F-SEO-04")]
    public async Task HomeData_DescribesTheStore()
    {
        Data(await Html("/")).ShouldBeEmpty();
        await AddProduct(await AddCategory("Curtain"), "Velvet");
        await InTenant(s => s.GetRequiredService<SiteSettingsService>().SaveAsync(
            new SiteSettingsInput
            {
                BusinessName = "پارچه‌سرا",
                Mobile = "09121234567",
                Address = "Rasht",
                SocialLinks = { [SocialNetwork.WhatsApp] = "09121234567", [SocialNetwork.Instagram] = "parche" },
            },
            Ct));

        var store = Data(await Html("/")).ShouldHaveSingleItem();

        Text(store, "@type").ShouldBe("Store");
        Text(store, "name").ShouldBe("پارچه‌سرا");
        Text(store, "telephone").ShouldBe("+989121234567");
        Text(store.GetProperty("address"), "streetAddress").ShouldBe("Rasht");
        store.GetProperty("sameAs").EnumerateArray().ShouldHaveSingleItem().GetString().ShouldNotBeNull().ShouldContain("instagram.com");
        store.TryGetProperty("logo", out _).ShouldBeFalse();
    }

    [Fact]
    [Trait("Feature", "F-SHP-13")]
    public async Task ChangedSlug_LeadsTheOldAddressToTheNewOneInOneStep()
    {
        var category = await AddCategory("Curtain");
        var id = await AddProduct(category, "one");
        await Rename(id, "مخمل");
        await Rename(id, "three");

        await Moved("/shop/p/one?color=x", "/shop/p/three?color=x");
        await Moved($"/shop/p/{Uri.EscapeDataString("مخمل")}", "/shop/p/three");
        (await Status("/shop/p/three")).ShouldBe(HttpStatusCode.OK);

        // Back to a name it had, and then something else under the name it left.
        await Rename(id, "one");
        (await Status("/shop/p/one")).ShouldBe(HttpStatusCode.OK);
        await Moved("/shop/p/three", "/shop/p/one");
        await AddProduct(category, "three");
        (await Status("/shop/p/three")).ShouldBe(HttpStatusCode.OK);

        await InTenant(s => s.GetRequiredService<ShopCategoryService>()
            .SaveAsync(category, new ShopCategoryInput { Name = "Curtain", Slug = "curtains", Status = PublishStatus.Published }, Ct));
        await Moved("/shop/c/curtain", "/shop/c/curtains");

        var page = new StorePageInput { Title = "Guide", BodyHtml = "x", Status = PublishStatus.Published };
        var pageId = await InTenant(s => s.GetRequiredService<StorePageService>().SaveAsync(null, page, Ct));
        page.Slug = "help";
        await InTenant(s => s.GetRequiredService<StorePageService>().SaveAsync(pageId, page, Ct));
        await Moved("/p/guide", "/p/help");

        // Another shop knows nothing of it.
        var (other, _) = await AddTenant(Vertical.FabricShop);
        (await _client.GetAsync($"{other}/p/guide", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Feature", "F-SHP-13")]
    public async Task ChangedSlug_OfADraft_LeavesNothingBehind()
    {
        var id = await AddProduct(await AddCategory("Curtain"), "one", p => p.Status = PublishStatus.Draft);
        await Rename(id, "two", PublishStatus.Published);

        (await Status("/shop/p/one")).ShouldBe(HttpStatusCode.NotFound);
        (await Status("/shop/p/two")).ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    [Trait("Feature", "F-SHP-14")]
    public async Task TrustBadge_WidensThePolicyByOneHostForThatShopOnly()
    {
        const string Host = "trustseal.enamad.ir";
        static string Policy(HttpResponseMessage response) => response.Headers.GetValues("Content-Security-Policy").Single();
        var before = await _client.GetAsync(_address + "/shop", Ct);
        (await before.Content.ReadAsStringAsync(Ct)).ShouldNotContain(Host);
        Policy(before).ShouldNotContain(Host);

        await InTenant(s => s.GetRequiredService<ShopSettingsService>()
            .SaveAsync(new ShopSettingsInput { ENamadId = "12345", ENamadCode = "AbC9" }, Ct));

        var response = await _client.GetAsync(_address + "/shop", Ct);
        var html = await response.Content.ReadAsStringAsync(Ct);
        html.ShouldContain($"href=\"https://{Host}/?id=12345&amp;Code=AbC9\"");
        html.ShouldContain($"src=\"https://{Host}/logo.aspx?id=12345&amp;Code=AbC9\"");
        Policy(response).ShouldBe(Policy(before).Replace("data:", $"data: https://{Host}", StringComparison.Ordinal));
        Policy(await _client.GetAsync(_address + "/robots.txt", Ct)).ShouldNotContain(Host);

        var (other, _) = await AddTenant(Vertical.FabricShop);
        Policy(await _client.GetAsync(other + "/shop", Ct)).ShouldNotContain(Host);
    }

    [Fact]
    [Trait("Feature", "F-SHP-63")]
    public async Task DomainProof_StandsOnTheHomePageAndAtItsAddressOfThatShopOnly()
    {
        const string Tag = "<meta name=\"enamad\" content=\"6852314\">";
        (await _client.GetStringAsync(_address + "/", Ct)).ShouldNotContain("name=\"enamad\"");
        (await Status("/6852314.txt")).ShouldBe(HttpStatusCode.NotFound);

        await InTenant(s => s.GetRequiredService<ShopSettingsService>()
            .SaveAsync(new ShopSettingsInput { ENamadProof = "6852314" }, Ct));

        (await _client.GetStringAsync(_address + "/", Ct)).ShouldContain(Tag);
        (await _client.GetStringAsync(_address + "/shop", Ct)).ShouldNotContain(Tag);
        (await _client.GetStringAsync(_address + "/6852314.txt", Ct)).ShouldBe("6852314");
        (await Status("/6852315.txt")).ShouldBe(HttpStatusCode.NotFound);
        (await _client.GetStringAsync(_address + "/robots.txt", Ct)).ShouldStartWith("User-agent");

        var (other, _) = await AddTenant(Vertical.FabricShop);
        (await _client.GetStringAsync(other + "/", Ct)).ShouldNotContain(Tag);
        (await _client.GetAsync(other + "/6852314.txt", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Also before the site is opened.
        (_address, _tenant) = await AddTenant(Vertical.FabricShop, TenantStatus.PendingSetup);
        await InTenant(s => s.GetRequiredService<ShopSettingsService>()
            .SaveAsync(new ShopSettingsInput { ENamadProof = "6852314" }, Ct));
        (await _client.GetStringAsync(_address + "/", Ct)).ShouldContain(Tag);
        (await Status("/6852314.txt")).ShouldBe(HttpStatusCode.OK);
    }

    private Task<Guid> Rename(Guid product, string slug, PublishStatus? status = null) => InTenant(async s =>
    {
        var products = s.GetRequiredService<ShopProductService>();
        var input = (await products.GetAsync(product, Ct)).Value;
        (input.Slug, input.Status) = (slug, status ?? input.Status);
        return await products.SaveAsync(product, input, Ct);
    });

    private async Task Moved(string from, string to)
    {
        var response = await _client.GetAsync(_address + from, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.MovedPermanently, from);
        response.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe(to);
    }

    private static List<JsonElement> Data(string html) =>
        [.. DataBlock().Matches(html).Select(m => JsonDocument.Parse(m.Groups[1].Value).RootElement)];

    private static string? Text(JsonElement element, string name) => element.GetProperty(name).GetString();

    [GeneratedRegex("<script type=\"application/ld\\+json\">(.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex DataBlock();
}
