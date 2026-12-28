using System.Data.Common;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Content.Services;
using Orak.Modules.Media.Services;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Public;

namespace Orak.IntegrationTests;

[Trait("Feature", "F-SHP-03")]
public sealed partial class ShopSiteTests(ShopSiteTests.Site site) : IClassFixture<ShopSiteTests.Site>, IAsyncLifetime
{
    private static int _tenants;

    /// <summary>Of the app that makes every page anew, unless a test chooses the other one.</summary>
    private HttpClient _client = site.Client;

    private string _address = null!;
    private Guid _tenant;

    /// <summary>For the services of the staff, where it matters to them; the site finds it out by itself.</summary>
    private Vertical? _kind;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => (_address, _tenant) = await AddTenant(Vertical.FabricShop);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Product_ShowsWhatTheStaffEntered()
    {
        var category = await AddCategory("Curtain 5");
        var (cover, red) = (await AddImage(), await AddImage());
        await AddProduct(category, "Velvet Royal", p =>
        {
            p.ShortDescription = "Soft <b>and</b> heavy";
            p.DescriptionHtml = "<p>For <strong>curtains</strong></p>";
            p.WidthCm = "280";
            p.Composition = "Polyester";
            p.SeoTitle = "Buy velvet";
            p.ImageIds = [cover];
            p.Variants =
            [
                new() { ColorName = "Red", ColorHex = "#8b0000", Stock = "0.5", ImageMediaId = red },
                new() { ColorName = "Blue", Stock = "10" },
                new() { ColorName = "Inactive", Stock = "10", IsActive = false },
            ];
        });
        await SaveSettings();

        var html = await Html("/shop/p/velvet-royal");

        html.ShouldContain("<title>Buy velvet | Test shop</title>");
        html.ShouldContain("<meta name=\"description\" content=\"Soft &lt;b&gt;and&lt;/b&gt; heavy\">");
        html.ShouldContain("۱۸۵٬۰۰۰ تومان / متر");
        html.ShouldContain("<p>For <strong>curtains</strong></p>");
        html.ShouldContain("۲۸۰ سانتی‌متر");
        html.ShouldContain("href=\"/shop/c/curtain-5\"");
        html.ShouldContain("fill=\"#8b0000\"");
        html.ShouldContain($"/media/{cover:N}/md");
        html.ShouldNotContain("Inactive");
        html.ShouldNotContain(" style=");
        Regex.Matches(html, "<script src=\"/js/([a-z]+)").Select(m => m.Groups[1].Value).ShouldBe(["theme", "gallery", "contact", "favorites", "install", "waiting"]);
        Regex.Count(html, "<h1").ShouldBe(1);

        // Without a gateway the shop is a catalogue.
        html.ShouldContain("href=\"tel:09121234567\"");
        html.ShouldContain("href=\"https://wa.me/989121234567\"");
        html.ShouldNotContain("action=\"/cart");

        // Less than the smallest quantity is left of the first colour, so the second is chosen.
        Chosen(html).ShouldBe("Blue");
        html.ShouldContain("موجود.");
    }

    [Fact]
    public async Task Product_ChosenColour_ShowsItsPictureFirstAndWhetherItIsSoldOut()
    {
        var category = await AddCategory("Curtain");
        var (cover, red) = (await AddImage(), await AddImage());
        await AddProduct(category, "Velvet", p =>
        {
            p.ImageIds = [cover];
            p.Variants = [new() { ColorName = "Blue", Stock = "10" }, new() { ColorName = "Red", Stock = "0", ImageMediaId = red }];
        });
        var html = await Html("/shop/p/velvet");
        html.IndexOf($"{cover:N}/md", StringComparison.Ordinal).ShouldBeLessThan(html.IndexOf($"{red:N}/md", StringComparison.Ordinal));

        var link = ColorLink().Matches(html)[1].Groups["href"].Value;
        var chosen = await Html(link);

        Chosen(chosen).ShouldBe("Red");
        chosen.ShouldNotContain("موجود.");
        chosen.IndexOf($"{red:N}/md", StringComparison.Ordinal).ShouldBeLessThan(chosen.IndexOf($"{cover:N}/md", StringComparison.Ordinal));

        foreach (var wrong in new[] { "x", Guid.CreateVersion7().ToString("N") })
        {
            Chosen(await Html($"/shop/p/velvet?color={wrong}")).ShouldBe("Blue");
        }
    }

    [Fact]
    public async Task NotPublished_IsNotFoundAndNotListed()
    {
        var category = await AddCategory("Curtain");
        await AddProduct(category, "Shown");
        await AddProduct(category, "Draft", p => p.Status = PublishStatus.Draft);
        await AddProduct(category, "Retired", p => p.Status = PublishStatus.Archived);
        await AddProduct(await AddCategory("Secret", PublishStatus.Draft), "Orphan");

        foreach (var path in new[] { "/shop/p/draft", "/shop/p/retired", "/shop/p/orphan", "/shop/p/none", "/shop/c/secret", "/shop/c/none" })
        {
            (await Status(path)).ShouldBe(HttpStatusCode.NotFound, path);
        }

        foreach (var path in new[] { "/", "/shop", "/shop/c/curtain", "/shop/p/shown" })
        {
            var html = await Html(path);
            html.ShouldContain("Shown", customMessage: path);
            foreach (var hidden in new[] { "Draft", "Retired", "Orphan", "Secret" })
            {
                html.ShouldNotContain(hidden, customMessage: path);
            }
        }
    }

    [Fact]
    public async Task List_PagesAndSorts()
    {
        var category = await AddCategory("Curtain");
        for (var i = 1; i <= ShopCatalogReader.PageSize + 1; i++)
        {
            await AddProduct(category, $"Fabric-{i}", p => p.PriceToman = $"{1000 + i}");
        }

        foreach (var path in new[] { "/shop", "/shop/c/curtain" })
        {
            Regex.Count(await Html(path), "class=\"card\"").ShouldBe(24, path);
            Regex.Count(await Html($"{path}?page=2"), "class=\"card\"").ShouldBe(1, path);
            foreach (var wrong in new[] { "0", "3", "-1", "x", "99999999999" })
            {
                (await Status($"{path}?page={wrong}")).ShouldBe(HttpStatusCode.NotFound, $"{path} {wrong}");
            }

            (await Html($"{path}?sort=price")).ShouldNotContain("/shop/p/fabric-25");
            var dearest = await Html($"{path}?sort=price-desc");
            dearest.ShouldContain("/shop/p/fabric-25");
            dearest.ShouldContain($"{path}?sort=price-desc&amp;page=2");
            (await Status($"{path}?sort=x")).ShouldBe(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task SoldOut_IsShownInTheList()
    {
        var category = await AddCategory("Curtain");
        await AddProduct(category, "Gone", p => p.Variants[0].Stock = "0.9");
        (await Html("/shop")).ShouldContain("ناموجود");

        await AddProduct(category, "Here");
        Regex.Count(await Html("/shop"), "ناموجود").ShouldBe(1);
    }

    [Fact]
    public async Task PersianAndUnusualSlugs_AreEncodedInLinksAndFound()
    {
        var category = await AddCategory("پارچه پرده‌ای");
        await AddProduct(category, "مخمل رویال ۲");

        var list = await Html("/shop");
        var product = Card().Match(list).Groups["href"].Value;

        product.ShouldBe("/shop/p/" + Uri.EscapeDataString("مخمل-رویال-2"));
        var html = await Html(product);
        html.ShouldContain("مخمل رویال ۲</h1>");
        (await Status(Regex.Match(html, "href=\"(/shop/c/[^\"]+)\"").Groups[1].Value)).ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Home_ShowsTheShopOnceItHasProducts()
    {
        (await Html("/")).ShouldContain("به‌زودی");
        (await Html("/shop")).ShouldContain("هنوز محصولی");

        await AddProduct(await AddCategory("Curtain"), "Velvet", p => p.IsFeatured = true);

        var html = await Html("/");
        html.ShouldNotContain("به‌زودی");
        html.ShouldContain("/shop/c/curtain");
        Regex.Count(html, "/shop/p/velvet").ShouldBe(1);
        html.ShouldContain("محصولات برگزیده");
    }

    [Fact]
    public async Task Pages_TakeTheSameNumberOfQueriesForManyProducts()
    {
        var category = await AddCategory("Curtain");
        var image = await AddImage();
        async Task Add(string name) => await AddProduct(category, name, p =>
        {
            p.IsFeatured = true;
            p.ImageIds = [image];
            p.Variants = [new() { ColorName = "a", Stock = "5" }, new() { ColorName = "b", Stock = "5" }];
        });
        await Add("one");
        await Add("two");
        string[] paths = ["/", "/shop", "/shop/c/curtain", "/shop/p/one"];
        var few = new List<int>();
        foreach (var path in paths)
        {
            few.Add(await Queries(path));
        }

        for (var i = 0; i < 10; i++)
        {
            await Add($"more-{i}");
        }

        for (var i = 0; i < paths.Length; i++)
        {
            (await Queries(paths[i])).ShouldBe(few[i], paths[i]);
            few[i].ShouldBeLessThanOrEqualTo(14, paths[i]);
        }
    }

    [Fact]
    public async Task ProductOfAnotherShop_IsNotFound()
    {
        await AddProduct(await AddCategory("Curtain"), "Velvet");
        var (other, _) = await AddTenant(Vertical.FabricShop);

        (await _client.GetAsync($"{other}/shop/p/velvet", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.GetAsync($"{other}/shop/c/curtain", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.GetStringAsync($"{other}/shop", Ct)).ShouldNotContain("Velvet");
    }

    [Fact]
    [Trait("Feature", "F-PUB-03")]
    public async Task RoutesOfAnotherVertical_AreAsMissingAsAnyUnknownPath()
    {
        var (bakery, _) = await AddTenant(Vertical.Bakery);
        async Task<(HttpStatusCode, string)> Get(string path)
        {
            var response = await _client.GetAsync(bakery + path, Ct);
            return (response.StatusCode, await response.Content.ReadAsStringAsync(Ct));
        }

        var unknown = await Get("/no-such-page");
        unknown.Item1.ShouldBe(HttpStatusCode.NotFound);
        foreach (var path in new[] { "/shop", "/SHOP", "/shop/", "/shop/c/a", "/shop/p/a" })
        {
            (await Get(path)).ShouldBe(unknown, path);
        }

        var home = await Get("/");
        home.Item1.ShouldBe(HttpStatusCode.OK);
        home.Item2.ShouldNotContain("href=\"/shop\"");
        (await Html("/")).ShouldContain("href=\"/shop\"");
    }

    [Fact]
    [Trait("Feature", "F-SHP-12")]
    public async Task StorePage_IsShownAndLinkedOnlyWhilePublished()
    {
        async Task<Guid> Save(StorePageInput input, Guid? id = null) => await InTenant(
            s => s.GetRequiredService<StorePageService>().SaveAsync(id, input, Ct));
        var about = new StorePageInput { Title = "About us 2", BodyHtml = "<p>Since <strong>1990</strong></p>" };
        var id = await Save(about);
        (await Status("/p/about-us-2")).ShouldBe(HttpStatusCode.NotFound);
        (await Html("/shop")).ShouldNotContain("/p/about-us-2");

        (about.Status, about.SeoDescription) = (PublishStatus.Published, "Who we are");
        await Save(about, id);
        await Save(new StorePageInput { Title = "Quiet", BodyHtml = "x", ShowInFooter = false, Status = PublishStatus.Published });

        var html = await Html("/p/about-us-2");
        html.ShouldContain("<title>About us ۲ | Test shop</title>");
        html.ShouldContain("content=\"Who we are\"");
        html.ShouldContain("<p>Since <strong>1990</strong></p>");
        (await Status("/p/quiet")).ShouldBe(HttpStatusCode.OK);
        var shop = await Html("/shop");
        shop.ShouldContain("href=\"/p/about-us-2\"");
        shop.ShouldNotContain("/p/quiet");

        var (bakery, _) = await AddTenant(Vertical.Bakery);
        (await _client.GetAsync($"{bakery}/p/about-us-2", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Feature", "F-PUB-05")]
    public async Task MissingPage_IsA404InTheLayoutOfTheSite()
    {
        foreach (var path in new[] { "/none", "/shop/p/none", "/shop?page=9", "/error" })
        {
            var response = await _client.GetAsync(_address + path, Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound, path);
            response.Headers.GetValues("X-Robots-Tag").ShouldBe(["noindex"]);
            response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
            var html = await response.Content.ReadAsStringAsync(Ct);
            html.ShouldContain("<title>صفحه پیدا نشد | Test shop</title>");
            html.ShouldContain("<header class=\"site-header\">");
        }

        // No page takes a form yet; the refusal of the antiforgery check has a page as well.
        var refused = await _client.PostAsync(_address + "/shop", null, Ct);
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync(Ct)).ShouldContain("<title>خطایی رخ داد | Test shop</title>");
    }

    [Fact]
    [Trait("Feature", "F-PUB-05")]
    public async Task TenantInSetup_ShowsComingSoonOnEveryPage()
    {
        (_address, _tenant) = await AddTenant(Vertical.FabricShop, TenantStatus.PendingSetup);
        await AddProduct(await AddCategory("Curtain"), "Velvet");

        foreach (var path in new[] { "/", "/shop", "/shop/p/velvet" })
        {
            var response = await _client.GetAsync(_address + path, Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.OK, path);
            response.Headers.GetValues("X-Robots-Tag").ShouldBe(["noindex"]);
            var html = await response.Content.ReadAsStringAsync(Ct);
            html.ShouldContain("<title>به‌زودی | Test shop</title>");
            html.ShouldNotContain("Velvet");
            html.ShouldNotContain("href=\"/shop\"");
        }
    }

    [Fact]
    [Trait("Feature", "F-PUB-05")]
    public async Task SuspendedTenant_IsUnavailableAndArchivedIsUnknown()
    {
        var (suspended, _) = await AddTenant(Vertical.FabricShop, TenantStatus.Suspended);
        var (archived, _) = await AddTenant(Vertical.FabricShop, TenantStatus.Archived);

        foreach (var path in new[] { "/", "/shop", "/theme.css" })
        {
            var response = await _client.GetAsync(suspended + path, Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable, path);
            response.Headers.GetValues("X-Robots-Tag").ShouldBe(["noindex"]);
            response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
            (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("موقتاً در دسترس نیست");
        }

        (await _client.GetAsync(archived, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Feature", "F-SEO-01")]
    public async Task Head_NamesTheAddressAndPreviewOfEachPage()
    {
        var category = await AddCategory("Curtain");
        var cover = await AddImage();
        for (var i = 0; i <= ShopCatalogReader.PageSize; i++)
        {
            await AddProduct(category, $"Velvet {i}", p => p.ImageIds = i == 0 ? [cover] : []);
        }

        await InTenant(s => s.GetRequiredService<SiteSettingsService>().SaveAsync(
            new SiteSettingsInput { BusinessName = "Test shop", DefaultSeoTitle = "Fabric in Tehran", DefaultSeoDescription = "All fabrics" }, Ct));

        async Task Canonical(string path, string expected)
        {
            var html = await Html(path);
            html.ShouldContain($"<link rel=\"canonical\" href=\"{_address}{expected}\">", customMessage: path);
            html.ShouldContain($"<meta property=\"og:url\" content=\"{_address}{expected}\">", customMessage: path);
        }

        await Canonical("/?utm_source=x", "/");
        await Canonical("/shop?x=1", "/shop");
        await Canonical("/shop?page=2", "/shop?page=2");
        await Canonical("/shop?page=2&sort=price", "/shop");
        await Canonical("/shop/c/curtain?sort=price-desc", "/shop/c/curtain");
        await Canonical("/shop/p/velvet-0?color=x", "/shop/p/velvet-0");

        var home = await Html("/");
        home.ShouldContain("<title>Fabric in Tehran</title>");
        home.ShouldContain("<meta name=\"description\" content=\"All fabrics\">");
        var product = await Html("/shop/p/velvet-0");
        product.ShouldContain($"<meta property=\"og:image\" content=\"{_address}/media/{cover:N}/lg\">");
        product.ShouldNotContain("All fabrics");
        product.ShouldNotContain("name=\"robots\"");

        var missing = await (await _client.GetAsync(_address + "/none", Ct)).Content.ReadAsStringAsync(Ct);
        missing.ShouldContain("<meta name=\"robots\" content=\"noindex\">");
        missing.ShouldNotContain("canonical");
    }

    [Theory]
    [Trait("Feature", "F-SEO-05")]
    [InlineData("/shop/", "/shop")]
    [InlineData("/SHOP/P/Velvet/?color=A&x=%20", "/shop/p/velvet?color=A&x=%20")]
    [InlineData("/shop/p/%D9%85%D8%AE%D9%85%D9%84/", "/shop/p/%D9%85%D8%AE%D9%85%D9%84")]
    public async Task UnusualSpelling_LeadsToTheOneAddress(string path, string expected)
    {
        var response = await _client.GetAsync(_address + path, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.MovedPermanently);
        response.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe(_address + expected);
    }

    [Fact]
    [Trait("Feature", "F-DOM-04")]
    public async Task HostThatIsNotPrimary_LeadsToThePrimaryOne()
    {
        // Before the first request: the resolver remembers a host for a minute.
        var host = $"parche{_tenant:N}.example.ir";
        await using (var scope = site.App.Services.CreateAsyncScope())
        {
            using var _ = scope.ServiceProvider.GetRequiredService<IPlatformOperationScope>().Begin();
            var db = scope.ServiceProvider.GetRequiredService<OrakDbContext>();
            var tenant = await db.Set<Tenant>().SingleAsync(t => t.Id == _tenant, Ct);
            (await db.Set<TenantDomain>().SingleAsync(d => d.TenantId == _tenant, Ct)).StopBeingPrimary();
            await db.SaveChangesAsync(Ct);
            var custom = TenantDomain.ForCustom(tenant, host);
            custom.ActivateAsPrimary(DateTimeOffset.UnixEpoch);
            db.Add(custom);
            await db.SaveChangesAsync(Ct);
        }

        var moved = await _client.GetAsync($"{_address}/Shop/?page=1", Ct);
        moved.StatusCode.ShouldBe(HttpStatusCode.MovedPermanently);
        moved.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe($"http://{host}/shop?page=1");
        (await _client.PostAsync($"{_address}/shop", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.PermanentRedirect);

        (await _client.GetStringAsync($"http://{host}/shop", Ct))
            .ShouldContain($"<link rel=\"canonical\" href=\"http://{host}/shop\">");
        (await Status("/.well-known/acme-challenge/x")).ShouldBe(HttpStatusCode.NotFound);
        (await Status("/health/live")).ShouldBe(HttpStatusCode.OK);
        (await Status("/css/site.css")).ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    [Trait("Feature", "F-SHP-04")]
    public async Task Cart_InACatalogue_DoesNotExist()
    {
        var category = await AddCategory("Curtain");
        await AddProduct(category, "Velvet");
        var variant = await Variant("velvet");

        (await Status("/cart")).ShouldBe(HttpStatusCode.NotFound);
        (await Post("Add", null, ("variant", $"{variant:N}"), ("quantity", "1"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Post("Update", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Post("Remove", null, ("variant", $"{variant:N}"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Html("/shop")).ShouldNotContain("/cart");
    }

    [Fact]
    [Trait("Feature", "F-SHP-04")]
    public async Task Cart_AddChangeAndRemove_WithFormsOnly()
    {
        await EnableOrdering();
        var category = await AddCategory("Curtain");
        await AddProduct(category, "Velvet", p =>
        {
            p.MinQuantity = "1";
            p.QuantityStep = "0.5";
            p.Variants = [new() { ColorName = "Blue", Stock = "10" }, new() { ColorName = "Red", Stock = "3" }];
        });
        var (blue, red) = (await Variant("velvet", "Blue"), await Variant("velvet", "Red"));
        var product = await Html("/shop/p/velvet");
        product.ShouldContain($"<input type=\"hidden\" name=\"variant\" value=\"{blue:N}\">");
        product.ShouldContain("action=\"/cart?handler=Add\"");
        product.ShouldNotContain("__RequestVerificationToken");
        product.ShouldNotContain("tel:");

        var added = await Post("Add", null, ("variant", $"{blue:N}"), ("quantity", "۲٫۵"));
        added.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        added.Headers.Location!.OriginalString.ShouldBe($"/cart?added={blue:N}");
        var header = added.Headers.GetValues("Set-Cookie").Single();
        header.ShouldStartWith($"orak.cart={blue:N}-2.5;");
        header.ShouldContain("httponly");
        header.ShouldContain("samesite=lax");

        // More of the same colour is added to it; another colour is another line.
        var cookie = Cookie(await Post("Add", Cookie(added), ("variant", $"{blue:N}"), ("quantity", "1")));
        cookie = Cookie(await Post("Add", cookie, ("variant", $"{red:N}"), ("quantity", "1")));
        cookie.ShouldBe($"{blue:N}-3.5_{red:N}-1");

        var response = await Get("/cart", cookie);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var html = await response.Content.ReadAsStringAsync(Ct);
        html.ShouldContain("۶۴۷٬۵۰۰ تومان");
        html.ShouldContain("<dd>۸۳۲٬۵۰۰ تومان</dd>");
        html.ShouldContain("سبد خرید (۲)");
        html.ShouldContain("content=\"noindex\"");
        html.ShouldNotContain(" style=");

        cookie = Cookie(await Post("Update", cookie, ($"quantities[{blue:N}]", "2"), ($"quantities[{red:N}]", "0")));
        cookie.ShouldBe($"{blue:N}-2");
        var removed = await Post("Remove", cookie, ("variant", $"{blue:N}"));
        Cookie(removed).ShouldBeEmpty();
        (await Read("/cart", null)).ShouldContain("سبد خرید شما خالی است.");
    }

    [Theory]
    [Trait("Feature", "F-SHP-04")]
    [InlineData("0.5", "۰٫۵ متر ممکن نیست. ۱ متر را انتخاب کنید.")]
    [InlineData("1.7", "۱٫۷ متر ممکن نیست. ۱٫۵ یا ۲ متر را انتخاب کنید.")]
    [InlineData("3.3", "۳٫۳ متر ممکن نیست. ۳ متر را انتخاب کنید.")]
    [InlineData("0", "۰ متر ممکن نیست. ۱ متر را انتخاب کنید.")]
    [InlineData("<b>", "این مقدار درست نیست. یک عدد بنویسید، مثلاً ۱.")]
    [InlineData("4", "فقط ۳ متر موجود است.")]
    public async Task Cart_QuantityThatCannotBeBought_GoesBackToTheProduct(string quantity, string message)
    {
        await EnableOrdering();
        await AddProduct(await AddCategory("Curtain"), "Velvet", p =>
        {
            p.MinQuantity = "1";
            p.QuantityStep = "0.5";
            p.Variants = [new() { Stock = "3.2" }];
        });
        var variant = await Variant("velvet");

        var refused = await Post("Add", null, ("variant", $"{variant:N}"), ("quantity", quantity));

        refused.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        refused.Headers.Contains("Set-Cookie").ShouldBeFalse();
        var html = await Html(refused.Headers.Location!.OriginalString);
        html.ShouldContain(message);
        html.ShouldContain($"value=\"{WebUtility.HtmlEncode(quantity)}\"");
    }

    [Fact]
    [Trait("Feature", "F-SHP-04")]
    public async Task Cart_ShowsWhatChangedSinceAdding()
    {
        await EnableOrdering();
        var category = await AddCategory("Curtain");
        foreach (var name in new[] { "Velvet", "Linen", "Silk" })
        {
            await AddProduct(category, name);
        }

        var (velvet, linen, silk) = (await Variant("velvet"), await Variant("linen"), await Variant("silk"));
        var cookie = $"{velvet:N}-2_{linen:N}-2_{silk:N}-2";
        await Change(async db =>
        {
            await db.Set<ShopProductVariant>().Where(v => v.Id == velvet)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.StockQuantity, 1.4m), Ct);
            await db.Set<ShopProduct>().Where(p => p.Slug == "linen")
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.UnitPriceRial, 2_000_000m), Ct);
            await db.Set<ShopProduct>().Where(p => p.Slug == "silk")
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PublishStatus.Archived), Ct);
        });

        var response = await Get("/cart", cookie);
        var html = await response.Content.ReadAsStringAsync(Ct);

        html.ShouldContain("فقط ۱ متر موجود است.");
        html.ShouldContain("<strong>۴۰۰٬۰۰۰ تومان</strong>");
        html.ShouldNotContain("Silk");
        html.ShouldContain("دیگر فروخته نمی‌شوند");
        Cookie(response).ShouldBe($"{velvet:N}-2_{linen:N}-2");

        // The typed text stays when it is not a number; the other line is saved.
        var wrong = await Post("Update", Cookie(response), ($"quantities[{velvet:N}]", "one"), ($"quantities[{linen:N}]", "3"));
        wrong.StatusCode.ShouldBe(HttpStatusCode.OK);
        Cookie(wrong).ShouldStartWith($"{velvet:N}-2_{linen:N}-3");
        (await wrong.Content.ReadAsStringAsync(Ct)).ShouldContain("value=\"one\"");
    }

    [Fact]
    [Trait("Feature", "F-SHP-04")]
    public async Task Cart_WithVariantOfAnotherTenant_DropsIt()
    {
        await EnableOrdering();
        await AddProduct(await AddCategory("Curtain"), "Foreign");
        var foreign = await Variant("foreign");
        (_address, _tenant) = await AddTenant(Vertical.FabricShop);
        await EnableOrdering();

        var response = await Get("/cart", $"{foreign:N}-1_{Guid.CreateVersion7():N}-1");
        var html = await response.Content.ReadAsStringAsync(Ct);

        html.ShouldNotContain("Foreign");
        html.ShouldContain("سبد خرید شما خالی است.");
        Cookie(response).ShouldBeEmpty();
        (await Post("Add", null, ("variant", $"{foreign:N}"), ("quantity", "1"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Feature", "F-SHP-04")]
    public async Task Cart_Full_SaysThatNothingWasAdded()
    {
        await EnableOrdering();
        await AddProduct(await AddCategory("Curtain"), "Velvet", p =>
            p.Variants = [.. Enumerable.Range(0, 31).Select(i => new ShopProductVariantInput { ColorName = $"C{i}", Stock = "5" })]);
        var variants = new List<Guid>();
        await Change(async db => variants.AddRange(
            await db.Set<ShopProductVariant>().OrderBy(v => v.SortOrder).Select(v => v.Id).ToListAsync(Ct)));
        var cookie = string.Join('_', variants.Take(30).Select(v => $"{v:N}-1"));

        var full = await Post("Add", cookie, ("variant", $"{variants[30]:N}"), ("quantity", "1"));

        full.StatusCode.ShouldBe(HttpStatusCode.OK);
        var html = await full.Content.ReadAsStringAsync(Ct);
        html.ShouldContain("بیشتر از ۳۰ ردیف");
        html.ShouldNotContain(">C30<");
    }

    [Theory]
    [Trait("Feature", "F-SHP-04")]
    [InlineData("https://evil.example")]
    [InlineData("null")]
    [InlineData(null)]
    public async Task Cart_FormOfAnotherSite_IsRefused(string? origin)
    {
        await EnableOrdering();
        await AddProduct(await AddCategory("Curtain"), "Velvet");
        var variant = await Variant("velvet");
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_address}/cart?handler=Add")
        {
            Content = new FormUrlEncodedContent([new("variant", $"{variant:N}"), new("quantity", "1")]),
        };
        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        var response = await _client.SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.Contains("Set-Cookie").ShouldBeFalse();
    }

    private static string Cookie(HttpResponseMessage response) =>
        response.Headers.GetValues("Set-Cookie").Select(c => Regex.Match(c, "^orak\\.cart=([^;]*)")).Single(m => m.Success).Groups[1].Value;

    private async Task<HttpResponseMessage> Send(HttpRequestMessage request, string? cart)
    {
        if (cart is not null)
        {
            request.Headers.Add("Cookie", $"orak.cart={cart}");
        }

        return await _client.SendAsync(request, Ct);
    }

    private Task<HttpResponseMessage> Get(string path, string? cart) =>
        Send(new HttpRequestMessage(HttpMethod.Get, _address + path), cart);

    private async Task<string> Read(string path, string? cart) =>
        await (await Get(path, cart)).Content.ReadAsStringAsync(Ct);

    private Task<HttpResponseMessage> Post(string handler, string? cart, params (string Name, string Value)[] fields)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"{_address}/cart?handler={handler}")
        {
            Content = new FormUrlEncodedContent(fields.Select(f => KeyValuePair.Create(f.Name, f.Value))),
        };
        request.Headers.Add("Origin", _address);
        return Send(request, cart);
    }

    private async Task Change(Func<OrakDbContext, Task> change)
    {
        await using var scope = site.App.Services.CreateAsyncScope();
        using var _ = scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(_tenant);
        await change(scope.ServiceProvider.GetRequiredService<OrakDbContext>());
    }

    private Task EnableOrdering() => Change(async db =>
    {
        var settings = new ShopSettings();
        db.Add(settings);
        settings.SetGatewayCredentials(GatewayCredentials
            .For(site.App.Services.GetRequiredService<IDataProtectionProvider>(), _tenant).Protect("merchant"));
        db.Entry(settings).Property(s => s.IsOnlineOrderingEnabled).CurrentValue = true;
        await db.SaveChangesAsync(Ct);
    });

    private async Task<Guid> Variant(string slug, string? color = null)
    {
        var id = Guid.Empty;
        await Change(async db => id = await db.Set<ShopProduct>().Where(p => p.Slug == slug)
            .SelectMany(p => p.Variants).Where(v => v.ColorName == color).Select(v => v.Id).SingleAsync(Ct));
        return id;
    }

    private static string Chosen(string html) =>
        Regex.Match(html, "aria-current=\"true\"[^>]*>(.*?)</a>", RegexOptions.Singleline).Groups[1].Value is var link
            ? Regex.Replace(link, "<svg.*?</svg>|<span.*?</span>", string.Empty, RegexOptions.Singleline).Trim()
            : string.Empty;

    private Task<string> Html(string path) => _client.GetStringAsync(_address + path, Ct);

    private async Task<HttpStatusCode> Status(string path) => (await _client.GetAsync(_address + path, Ct)).StatusCode;

    private async Task<int> Queries(string path)
    {
        // The first request may fill caches.
        await Html(path);
        var before = site.Commands.Count;
        await Html(path);
        return site.Commands.Count - before;
    }

    private async Task<(string Address, Guid Id)> AddTenant(Vertical vertical, TenantStatus status = TenantStatus.Active)
    {
        var slug = $"site{Interlocked.Increment(ref _tenants)}";
        await using var scope = site.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrakDbContext>();
        using var _ = scope.ServiceProvider.GetRequiredService<IPlatformOperationScope>().Begin();
        var tenant = Tenant.Create("Test shop", slug, vertical).Value;
        if (status == TenantStatus.Active)
        {
            tenant.Activate(DateTimeOffset.UnixEpoch).Error.ShouldBeNull();
        }

        db.AddRange(tenant, TenantDomain.ForPlatform(tenant, "orak.localhost"));
        db.Entry(tenant).Property(t => t.Status).CurrentValue = status;
        await db.SaveChangesAsync(Ct);
        return ($"http://{slug}.orak.localhost", tenant.Id);
    }

    /// <summary>As a request of the panel of the shop has it.</summary>
    private IDisposable? Enter(IServiceProvider services)
    {
        if (_kind is not { } kind)
        {
            return services.GetRequiredService<ITenantContext>().BeginScope(_tenant);
        }

        services.GetRequiredService<ITenantContextAccessor>().Set(new TenantInfo(_tenant, "test", "Test shop", kind, TenantStatus.Active, null));
        return null;
    }

    private async Task<T> InTenant<T>(Func<IServiceProvider, Task<Result<T>>> action)
    {
        await using var scope = site.App.Services.CreateAsyncScope();
        using var _ = Enter(scope.ServiceProvider);
        var result = await action(scope.ServiceProvider);
        result.Error.ShouldBeNull();
        return result.Value;
    }

    private Task<Guid> AddCategory(string name, PublishStatus status = PublishStatus.Published) =>
        InTenant(s => s.GetRequiredService<ShopCategoryService>()
            .SaveAsync(null, new ShopCategoryInput { Name = name, Status = status }, Ct));

    private Task<Guid> AddProduct(Guid category, string name, Action<ShopProductInput>? change = null)
    {
        var input = new ShopProductInput
        {
            Name = name,
            CategoryId = category,
            PriceToman = "185000",
            Status = PublishStatus.Published,
            Variants = [new() { Stock = "10" }],
        };
        change?.Invoke(input);
        return InTenant(s => s.GetRequiredService<ShopProductService>().SaveAsync(null, input, Ct));
    }

    private Task<Guid> AddImage() => InTenant(s => s.GetRequiredService<IMediaService>()
        .UploadAsync("a.png", new MemoryStream(TestImages.Png(1000, 700)), Ct));

    private Task<SiteSettingsInput> SaveSettings() => InTenant(s => s.GetRequiredService<SiteSettingsService>()
        .SaveAsync(
            new SiteSettingsInput
            {
                BusinessName = "Test shop",
                Mobile = "09121234567",
                SocialLinks = { [SocialNetwork.WhatsApp] = "09121234567" },
            },
            Ct));

    [GeneratedRegex("href=\"(?<href>/shop/p/[^\"]+color=[0-9a-f]{32})\"")]
    private static partial Regex ColorLink();

    [GeneratedRegex("class=\"card\">\\s*<a href=\"(?<href>[^\"]+)\"")]
    private static partial Regex Card();

    /// <summary>The public app over one database, with a user who may also enter the catalogue.</summary>
    public sealed class Site(SqlServerFixture sql) : IAsyncLifetime
    {
        public WebApplicationFactory<PublicHost> App { get; private set; } = null!;

        public HttpClient Client { get; private set; } = null!;

        /// <summary>
        /// The site as visitors get it, with the page cache and the real clock. Only visited: <see cref="App"/> makes the
        /// changes, as the CMS does in a process of its own.
        /// </summary>
        public WebApplicationFactory<PublicHost> CachedApp { get; private set; } = null!;

        public HttpClient CachedClient { get; private set; } = null!;

        public FakeTimeProvider Clock { get; } = new(TimeProvider.System.GetUtcNow());

        public string ConnectionString { get; } = sql.ConnectionString(SqlServerFixture.UniqueName("shopsite"));

        /// <summary>Where <see cref="App"/> keeps its files; each host would else have a folder of its own.</summary>
        public string StorageRoot => App.Services.GetRequiredService<IConfiguration>()["Storage:Root"]!;

        internal CommandCounter Commands { get; } = new();

        public async ValueTask InitializeAsync()
        {
            App = WebHosts.Host<PublicHost>(
                ConnectionString,
                configure: builder => builder.ConfigureTestServices(services =>
                {
                    services.AddSingleton<TimeProvider>(Clock);
                    services.AddSingleton<IStartupFilter, RemoteAddressFilter>();
                    services.AddSingleton<ICurrentUser>(
                        new TestUser { UserId = Guid.CreateVersion7(), Role = Roles.TenantOwner });
                    services.ConfigureDbContext<OrakDbContext>(options => options.AddInterceptors(Commands));
                }));
            // A test says itself what its visitor sends.
            Client = App.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
            await using var scope = App.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<OrakDbContext>().Database.MigrateAsync();
            CachedApp = App.WithWebHostBuilder(builder => builder
                .UseSetting("Features:PageCache", "true")
                .UseSetting("Features:DataCache", "true")
                .UseSetting("Storage:Root", StorageRoot)
                .ConfigureTestServices(services => services.AddSingleton(TimeProvider.System)));
            CachedClient = CachedApp.CreateClient(
                new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
        }

        public async ValueTask DisposeAsync()
        {
            await CachedApp.DisposeAsync();
            await App.DisposeAsync();
        }
    }

    internal sealed class BrokenConnectionException() : DbException("broken by a test");

    internal sealed class CommandCounter : DbCommandInterceptor
    {
        private int _count;

        public int Count => _count;

        /// <summary>A query that contains this fails, as if the database went away; null lets all pass.</summary>
        public string? BreakOn { get; set; }

        /// <summary>Runs before each query.</summary>
        public Func<Task>? BeforeQuery { get; set; }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            // The poller of the page cache asks every two seconds, also in the middle of a request.
            if (!command.CommandText.Contains("[CacheInvalidations]", StringComparison.Ordinal))
            {
                Interlocked.Increment(ref _count);
            }

            if (BreakOn is { } text && command.CommandText.Contains(text, StringComparison.Ordinal))
            {
                throw new BrokenConnectionException();
            }

            if (BeforeQuery is { } before)
            {
                await before();
            }

            return result;
        }
    }
}
