using System.Data.Common;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Content.Services;
using Orak.Modules.Media.Services;
using Orak.Modules.Platform.Domain;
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

    private string _address = null!;
    private Guid _tenant;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => (_address, _tenant) = await AddTenant(Vertical.Shop);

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
        html.ShouldNotContain("<script");
        Regex.Count(html, "<h1").ShouldBe(1);

        // Without a gateway the shop is a catalogue.
        html.ShouldContain("href=\"tel:09121234567\"");
        html.ShouldContain("href=\"https://wa.me/989121234567\"");
        html.ShouldNotContain("<form");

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
        await AddProduct(category, "Old", p => p.Status = PublishStatus.Archived);
        await AddProduct(await AddCategory("Hidden", PublishStatus.Draft), "Orphan");

        foreach (var path in new[] { "/shop/p/draft", "/shop/p/old", "/shop/p/orphan", "/shop/p/none", "/shop/c/hidden", "/shop/c/none" })
        {
            (await Status(path)).ShouldBe(HttpStatusCode.NotFound, path);
        }

        foreach (var path in new[] { "/", "/shop", "/shop/c/curtain", "/shop/p/shown" })
        {
            var html = await Html(path);
            html.ShouldContain("Shown", customMessage: path);
            foreach (var hidden in new[] { "Draft", "Old", "Orphan", "Hidden" })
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
        Regex.Count(html, "/shop/p/velvet").ShouldBe(2);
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
            few[i].ShouldBeLessThanOrEqualTo(10, paths[i]);
        }
    }

    [Fact]
    public async Task ProductOfAnotherShop_IsNotFound()
    {
        await AddProduct(await AddCategory("Curtain"), "Velvet");
        var (other, _) = await AddTenant(Vertical.Shop);

        (await site.Client.GetAsync($"{other}/shop/p/velvet", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await site.Client.GetAsync($"{other}/shop/c/curtain", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await site.Client.GetStringAsync($"{other}/shop", Ct)).ShouldNotContain("Velvet");
    }

    [Fact]
    [Trait("Feature", "F-PUB-03")]
    public async Task RoutesOfAnotherVertical_AreAsMissingAsAnyUnknownPath()
    {
        var (bakery, _) = await AddTenant(Vertical.Bakery);
        async Task<(HttpStatusCode, string)> Get(string path)
        {
            var response = await site.Client.GetAsync(bakery + path, Ct);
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
        (await site.Client.GetAsync($"{bakery}/p/about-us-2", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Feature", "F-PUB-05")]
    public async Task MissingPage_IsA404InTheLayoutOfTheSite()
    {
        foreach (var path in new[] { "/none", "/shop/p/none", "/shop?page=9", "/error" })
        {
            var response = await site.Client.GetAsync(_address + path, Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound, path);
            response.Headers.GetValues("X-Robots-Tag").ShouldBe(["noindex"]);
            response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
            var html = await response.Content.ReadAsStringAsync(Ct);
            html.ShouldContain("<title>صفحه پیدا نشد | Test shop</title>");
            html.ShouldContain("<header class=\"site-header\">");
        }

        // No page takes a form yet; the refusal of the antiforgery check has a page as well.
        var refused = await site.Client.PostAsync(_address + "/shop", null, Ct);
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync(Ct)).ShouldContain("<title>خطایی رخ داد | Test shop</title>");
    }

    [Fact]
    [Trait("Feature", "F-PUB-05")]
    public async Task TenantInSetup_ShowsComingSoonOnEveryPage()
    {
        (_address, _tenant) = await AddTenant(Vertical.Shop, TenantStatus.PendingSetup);
        await AddProduct(await AddCategory("Curtain"), "Velvet");

        foreach (var path in new[] { "/", "/shop", "/shop/p/velvet" })
        {
            var response = await site.Client.GetAsync(_address + path, Ct);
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
        var (suspended, _) = await AddTenant(Vertical.Shop, TenantStatus.Suspended);
        var (archived, _) = await AddTenant(Vertical.Shop, TenantStatus.Archived);

        foreach (var path in new[] { "/", "/shop", "/theme.css" })
        {
            var response = await site.Client.GetAsync(suspended + path, Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable, path);
            response.Headers.GetValues("X-Robots-Tag").ShouldBe(["noindex"]);
            response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
            (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("موقتاً در دسترس نیست");
        }

        (await site.Client.GetAsync(archived, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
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

        var missing = await (await site.Client.GetAsync(_address + "/none", Ct)).Content.ReadAsStringAsync(Ct);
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
        var response = await site.Client.GetAsync(_address + path, Ct);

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

        var moved = await site.Client.GetAsync($"{_address}/Shop/?page=1", Ct);
        moved.StatusCode.ShouldBe(HttpStatusCode.MovedPermanently);
        moved.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe($"http://{host}/shop?page=1");
        (await site.Client.PostAsync($"{_address}/shop", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.PermanentRedirect);

        (await site.Client.GetStringAsync($"http://{host}/shop", Ct))
            .ShouldContain($"<link rel=\"canonical\" href=\"http://{host}/shop\">");
        (await Status("/.well-known/acme-challenge/x")).ShouldBe(HttpStatusCode.NotFound);
        (await Status("/health/live")).ShouldBe(HttpStatusCode.OK);
        (await Status("/css/site.css")).ShouldBe(HttpStatusCode.OK);
    }

    private static string Chosen(string html) =>
        Regex.Match(html, "aria-current=\"true\"[^>]*>(.*?)</a>", RegexOptions.Singleline).Groups[1].Value is var link
            ? Regex.Replace(link, "<svg.*?</svg>|<span.*?</span>", string.Empty, RegexOptions.Singleline).Trim()
            : string.Empty;

    private Task<string> Html(string path) => site.Client.GetStringAsync(_address + path, Ct);

    private async Task<HttpStatusCode> Status(string path) => (await site.Client.GetAsync(_address + path, Ct)).StatusCode;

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

    private async Task<T> InTenant<T>(Func<IServiceProvider, Task<Result<T>>> action)
    {
        await using var scope = site.App.Services.CreateAsyncScope();
        using var _ = scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(_tenant);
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

        internal CommandCounter Commands { get; } = new();

        public async ValueTask InitializeAsync()
        {
            App = WebHosts.Host<PublicHost>(
                sql.ConnectionString(SqlServerFixture.UniqueName("shopsite")),
                configure: builder => builder.ConfigureTestServices(services =>
                {
                    services.AddSingleton<ICurrentUser>(
                        new TestUser { UserId = Guid.CreateVersion7(), Role = Roles.TenantOwner });
                    services.ConfigureDbContext<OrakDbContext>(options => options.AddInterceptors(Commands));
                }));
            Client = App.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            await using var scope = App.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<OrakDbContext>().Database.MigrateAsync();
        }

        public async ValueTask DisposeAsync() => await App.DisposeAsync();
    }

    internal sealed class CommandCounter : DbCommandInterceptor
    {
        private int _count;

        public int Count => _count;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _count);
            return ValueTask.FromResult(result);
        }
    }
}
