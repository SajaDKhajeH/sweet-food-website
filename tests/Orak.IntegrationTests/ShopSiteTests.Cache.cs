using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Content.Services;
using Orak.Modules.Media.Services;
using Orak.Modules.Platform.Domain;
using Orak.Modules.Platform.Services;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.Persistence.Caching;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Cms;
using Orak.Web.Public;

namespace Orak.IntegrationTests;

/// <summary>
/// The page cache. Each making of a page has an ETag of its own, so an ETag that is the same means the same page from the
/// cache.
/// </summary>
public sealed partial class ShopSiteTests
{
    [Fact]
    [Trait("Feature", "F-PUB-04")]
    public async Task Cached_PageIsMadeOnceAndSentOnlyWhenTheBrowserDoesNotHaveIt()
    {
        await UseCachedShop();

        foreach (var path in new[] { "/", "/shop", "/shop?sort=price", "/shop/c/curtain", "/shop/p/velvet", "/p/about", "/sitemap.xml" })
        {
            var first = await _client.GetAsync(_address + path, Ct);
            var second = await _client.GetAsync(_address + path, Ct);

            first.StatusCode.ShouldBe(HttpStatusCode.OK, path);
            Tag(second).ShouldNotBeNull(path).ShouldBe(Tag(first), path);
            (await second.Content.ReadAsStringAsync(Ct)).ShouldBe(await first.Content.ReadAsStringAsync(Ct), path);
            second.Content.Headers.ContentType.ShouldBe(first.Content.Headers.ContentType, path);
            second.Headers.CacheControl!.ToString().ShouldBe("no-cache, private", path);

            // What belongs to the answer and not to the page is new.
            second.Headers.GetValues("X-Correlation-ID").Single().ShouldNotBe(first.Headers.GetValues("X-Correlation-ID").Single());
            second.Headers.GetValues("Content-Security-Policy").ShouldBe(first.Headers.GetValues("Content-Security-Policy"));

            using var again = new HttpRequestMessage(HttpMethod.Get, _address + path);
            again.Headers.TryAddWithoutValidation("If-None-Match", Tag(first));
            var unchanged = await _client.SendAsync(again, Ct);
            unchanged.StatusCode.ShouldBe(HttpStatusCode.NotModified, path);
            Tag(unchanged).ShouldBe(Tag(first), path);
        }

        // The rest of the query is no other page, and cannot leave anything in this one.
        var plain = await _client.GetAsync(_address + "/shop/p/velvet", Ct);
        var tracked = await _client.GetAsync(_address + "/shop/p/velvet?utm_source=evil&q=evil", Ct);
        Tag(tracked).ShouldBe(Tag(plain));
    }

    [Theory]
    [Trait("Feature", "F-PUB-04")]
    [InlineData("price", "/shop/p/velvet")]
    [InlineData("price", "/shop")]
    [InlineData("price", "/")]
    [InlineData("stock", "/shop/p/velvet")]
    [InlineData("delete product", "/shop")]
    [InlineData("category", "/shop/c/curtain")]
    [InlineData("move category", "/shop")]
    [InlineData("hero", "/")]
    [InlineData("site", "/p/about")]
    [InlineData("site", "/manifest.webmanifest")]
    [InlineData("page", "/p/about")]
    [InlineData("delete page", "/shop")]
    [InlineData("alt text", "/shop/p/velvet")]
    [InlineData("shipping", "/")]
    public async Task Cached_ChangeInTheCms_ShowsWithinFiveSecondsAndLeavesOtherShopsAlone(string change, string path)
    {
        await UseCachedShop();
        var other = (_address, _tenant);
        await UseCachedShop();
        var before = Tag(await _client.GetAsync(_address + path, Ct)).ShouldNotBeNull();
        var beforeOfOther = Tag(await _client.GetAsync(other._address + path, Ct)).ShouldNotBeNull();

        await (change switch
        {
            "price" => EditProduct(p => p.PriceToman = "99000"),
            "stock" => EditProduct(p => p.Variants[0].Stock = "0"),
            "delete product" => Do<ShopProductService>(async s => await s.DeleteAsync(await ProductId(), Ct)),
            "category" => EditCategory(c => c.Name = "Renamed"),
            "move category" => Do<ShopCategoryService>(async s => await s.PlaceAsync((await s.ListAsync(Ct)).Value[0].Id, 1, Ct)),
            "hero" => Do<ShopSettingsService>(async s =>
            {
                var input = (await s.GetAsync(Ct)).Value;
                input.HeroTitle = "New hero";
                return await s.SaveAsync(input, Ct);
            }),
            "site" => Do<SiteSettingsService>(async s =>
            {
                var input = (await s.GetAsync(Ct)).Value;
                input.BusinessName = "New name";
                return await s.SaveAsync(input, Ct);
            }),
            "page" => Do<StorePageService>(async s =>
            {
                var id = (await s.ListAsync(Ct)).Value[0].Id;
                var input = (await s.GetAsync(id, Ct)).Value;
                input.BodyHtml = "<p>New text</p>";
                return await s.SaveAsync(id, input, Ct);
            }),
            "delete page" => Do<StorePageService>(async s => await s.DeleteAsync((await s.ListAsync(Ct)).Value[0].Id, Ct)),
            "alt text" => Do<IMediaLibrary>(async s =>
                await s.DescribeAsync((await s.ListAsync(null, 1, Ct)).Value.Items[0].Id, "New description", Ct)),
            "shipping" => Do<ShippingMethodService>(async s =>
                await s.SaveAsync(null, new ShippingMethodInput { Name = "Post", PriceToman = "0", IsActive = true }, Ct)),
            _ => throw new ArgumentOutOfRangeException(nameof(change)),
        });

        await Eventually(async () => Tag(await _client.GetAsync(_address + path, Ct)) != before);
        var expected = await site.Client.GetStringAsync(_address + path, Ct);
        (await Html(path)).ShouldBe(expected);
        Tag(await _client.GetAsync(other._address + path, Ct)).ShouldBe(beforeOfOther);
    }

    [Fact]
    [Trait("Feature", "F-PUB-04")]
    public async Task Cached_OrderOnThisSite_ShowsAtOnceAndItsCancellationSoon()
    {
        _client = site.CachedClient;
        var velvet = await AddOrderable();
        (await Html("/shop/p/velvet")).ShouldContain("/cart?handler=Add");
        var cart = $"{velvet:N}-10";

        (await SendCheckout(await OpenCheckout(cart), cart)).StatusCode.ShouldBe(HttpStatusCode.Redirect);

        (await Html("/shop/p/velvet")).ShouldNotContain("/cart?handler=Add");
        (await Html("/shop")).ShouldContain("ناموجود");

        await NextPoll();
        (await Html("/shop")).ShouldContain("ناموجود");
        (await Handle(async s => await s.CancelAsync((await Orders()).Single().Id, OrderCancelReason.Other, Ct))).Error.ShouldBeNull();
        await Eventually(async () => !(await Html("/shop")).Contains("ناموجود", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Feature", "F-PUB-04")]
    public async Task Cached_HeaderCountsTheCartOfEachVisitor()
    {
        _client = site.CachedClient;
        var velvet = await AddOrderable();
        var linen = await AddColour("Linen");

        for (var round = 0; round < 2; round++)
        {
            (await Read("/shop", null)).ShouldContain("سبد خرید (۰)");
            (await Read("/shop", $"{velvet:N}-1")).ShouldContain("سبد خرید (۱)");
            (await Read("/shop", $"{velvet:N}-1_{linen:N}-2")).ShouldContain("سبد خرید (۲)");
        }
    }

    [Fact]
    [Trait("Feature", "F-PUB-04")]
    public async Task NeverCached_WhatIsPersonalOrHasNoEnd()
    {
        await UseCachedShop();
        var velvet = await Variant("velvet", "Blue");
        await EnableOrdering();

        foreach (var path in new[]
        {
            "/shop?q=velvet", "/shop?color=Blue", "/shop?material=x", "/shop?usage=x", "/shop?min=1", "/shop?available=1", "/shop?category=curtain",
            "/shop?sort=x", "/shop?page=01", "/shop?page=1&page=1", "/shop/p/velvet?color=x", $"/shop/p/velvet?color={velvet:D}",
            $"/shop/p/velvet?color={velvet:N}&quantity=<b>", "/cart", "/shop/p/none", "/none", "/theme.css",
        })
        {
            Tag(await _client.GetAsync(_address + path, Ct)).ShouldBeNull(path);
        }

        // Made up: it shows the page, but does not fill the memory.
        var madeUp = $"/shop/p/velvet?color={Guid.CreateVersion7():N}";
        Tag(await _client.GetAsync(_address + madeUp, Ct)).ShouldNotBe(Tag(await _client.GetAsync(_address + madeUp, Ct)));
        var real = $"/shop/p/velvet?color={velvet:N}";
        Tag(await _client.GetAsync(_address + real, Ct)).ShouldBe(Tag(await _client.GetAsync(_address + real, Ct)));

        // A new page has to choose to be kept.
        site.CachedApp.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IOutputCachePolicy>() is not null || e.Metadata.GetMetadata<OutputCacheAttribute>() is not null)
            .Select(e => "/" + e.RoutePattern.RawText!.Trim('/')).Distinct()
            .ShouldBe(
                [
                    "/", "/Index", "/sitemap.xml", "/manifest.webmanifest", "/app-icon/{name}",
                    "/shop", "/shop/c/{slug}", "/shop/p/{slug}", "/shop/p/{slug}/reviews", "/p/{slug}",
                    "/services", "/services/{slug}", "/portfolio", "/portfolio/{slug}", "/about", "/contact",
                ],
                ignoreOrder: true);

        (_address, _tenant) = await AddTenant(Vertical.FabricShop, TenantStatus.PendingSetup);
        Tag(await _client.GetAsync(_address + "/shop", Ct)).ShouldBeNull();
    }

    [Fact]
    [Trait("Feature", "F-PUB-04")]
    public async Task Cached_TrustBadge_KeepsItsPolicy()
    {
        await UseCachedShop();
        await InTenant(s => s.GetRequiredService<ShopSettingsService>()
            .SaveAsync(new ShopSettingsInput { ENamadId = "12345", ENamadCode = "AbC9" }, Ct));

        await NextPoll();
        var made = await _client.GetAsync(_address + "/shop", Ct);
        var kept = await _client.GetAsync(_address + "/shop", Ct);

        Tag(kept).ShouldBe(Tag(made));
        kept.Headers.GetValues("Content-Security-Policy").Single().ShouldContain("https://trustseal.enamad.ir");
    }

    [Fact]
    [Trait("Feature", "F-PUB-04")]
    public async Task Cached_PageMadeWhileSomethingChanged_IsNotKept()
    {
        await UseCachedShop();
        await _client.GetAsync(_address + "/shop", Ct); // The address is known from here on: the next query is for the page.
        var cache = site.CachedApp.Services.GetRequiredService<PageCache>();
        await cache.ForgetAsync(_tenant);

        // The change is noticed in the middle of the making.
        site.Commands.BeforeQuery = () =>
        {
            site.Commands.BeforeQuery = null;
            return cache.ForgetAsync(_tenant);
        };
        var during = Tag(await _client.GetAsync(_address + "/shop", Ct));

        var after = Tag(await _client.GetAsync(_address + "/shop", Ct));
        after.ShouldNotBe(during);
        Tag(await _client.GetAsync(_address + "/shop", Ct)).ShouldBe(after);
    }

    [Fact]
    [Trait("Feature", "F-DOM-01")]
    [Trait("Feature", "F-PUB-04")]
    public async Task Cached_SuspendedShop_ClosesWithinFiveSeconds()
    {
        await UseCachedShop();

        await using (var scope = site.App.Services.CreateAsyncScope())
        {
            var services = scope.ServiceProvider;
            using var platform = services.GetRequiredService<IPlatformOperationScope>().Begin();
            var management = ActivatorUtilities.CreateInstance<TenantManagement>(services, new Everything());
            (await management.SuspendAsync(_tenant, "Unpaid", Ct)).Error.ShouldBeNull();
        }

        await Eventually(async () => await Status("/shop") == HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    [Trait("Feature", "F-PUB-04")]
    public async Task Poller_NoticesARowThatAppearsAfterAYoungerOne()
    {
        var clock = new FakeTimeProvider(TimeProvider.System.GetUtcNow());
        var cache = NewCache(clock);
        using var poller = NewPoller(cache, clock);
        cache.IsUsable.ShouldBeFalse();
        await poller.PollAsync(Ct);
        cache.IsUsable.ShouldBeTrue();
        var (slow, fast) = (Guid.CreateVersion7(), Guid.CreateVersion7());

        await using var slowScope = site.App.Services.CreateAsyncScope();
        var slowDb = slowScope.ServiceProvider.GetRequiredService<OrakDbContext>();
        using var slowTenant = slowScope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(slow);
        await using var transaction = await slowDb.Database.BeginTransactionAsync(Ct);
        slowScope.ServiceProvider.GetRequiredService<ICacheInvalidationPublisher>().Publish(CacheTags.Pages);
        await slowDb.SaveChangesAsync(Ct);
        await Publish(fast);

        await poller.PollAsync(Ct);
        (cache.VersionOf(slow), cache.VersionOf(fast)).ShouldBe((0, 1));

        clock.Advance(TimeSpan.FromMinutes(1));
        await transaction.CommitAsync(Ct);
        await poller.PollAsync(Ct);
        await poller.PollAsync(Ct);
        (cache.VersionOf(slow), cache.VersionOf(fast)).ShouldBe((1, 1));

        // Settled rows are not read again, and new ones still are.
        clock.Advance(TimeSpan.FromMinutes(3));
        await poller.PollAsync(Ct);
        await Publish(slow);
        await poller.PollAsync(Ct);
        (cache.VersionOf(slow), cache.VersionOf(fast)).ShouldBe((2, 1));
    }

    [Fact]
    [Trait("Feature", "F-PUB-04")]
    public async Task Poller_AfterARestart_StartsBehindTheOldRows()
    {
        var tenant = Guid.CreateVersion7();
        await Publish(tenant);
        var clock = new FakeTimeProvider(site.Clock.GetUtcNow() + TimeSpan.FromHours(1));
        var cache = NewCache(clock);
        using var poller = NewPoller(cache, clock);

        await poller.PollAsync(Ct);

        cache.VersionOf(tenant).ShouldBe(0);
    }

    [Fact]
    [Trait("Feature", "F-PUB-04")]
    public void Cache_WithoutNewsOrSwitchedOff_IsNotUsed()
    {
        var clock = new FakeTimeProvider();
        var cache = NewCache(clock);
        cache.SetUpToDate(clock.GetTimestamp());
        clock.Advance(PageCache.TrustedFor);
        cache.IsUsable.ShouldBeTrue();
        clock.Advance(TimeSpan.FromSeconds(1));
        cache.IsUsable.ShouldBeFalse();

        var off = NewCache(clock, isOn: false);
        off.SetUpToDate(clock.GetTimestamp());
        off.IsUsable.ShouldBeFalse();
    }

    [Fact]
    [Trait("Feature", "F-PUB-04")]
    public async Task Cleanup_RemovesRowsOfYesterday()
    {
        var (old, young) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        await Publish(old);
        site.Clock.Advance(TimeSpan.FromHours(23));
        await Publish(young);
        site.Clock.Advance(TimeSpan.FromHours(2));
        using var job = new CacheInvalidationCleanupJob(
            site.App.Services.GetRequiredService<IServiceScopeFactory>(), site.Clock, new WorkerRuns(site.Clock), NullLogger<CacheInvalidationCleanupJob>.Instance);

        await job.CleanAsync(Ct);

        (await Rows(old), await Rows(young)).ShouldBe((0, 1));
    }

    private static string? Tag(HttpResponseMessage response) => response.Headers.ETag?.ToString();

    private static async Task Eventually(Func<Task<bool>> isTrue)
    {
        var watch = Stopwatch.StartNew();
        while (!await isTrue())
        {
            watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(5));
            await Task.Delay(100, Ct);
        }
    }

    private static PageCache NewCache(TimeProvider clock, bool isOn = true)
    {
        var features = new FeatureOptions();
        features.Switches[PageCache.Feature] = isOn;
        return new PageCache(new NoStore(), Options.Create(features), clock);
    }

    private CacheInvalidationPoller NewPoller(PageCache cache, TimeProvider clock) => new(
        site.App.Services.GetRequiredService<IServiceScopeFactory>(), cache, clock, NullLogger<CacheInvalidationPoller>.Instance);

    /// <summary>A shop with something of everything, seen through the app that keeps pages.</summary>
    private async Task UseCachedShop()
    {
        _client = site.CachedClient;
        (_address, _tenant) = await AddTenant(Vertical.FabricShop);
        var image = await AddImage();
        await AddProduct(await AddCategory("Curtain"), "Velvet", p =>
        {
            p.ImageIds = [image];
            p.Variants = [new() { ColorName = "Blue", Stock = "10" }];
        });
        await AddCategory("Dress");
        await SaveSettings();
        await InTenant(s => s.GetRequiredService<StorePageService>().SaveAsync(
            null, new StorePageInput { Title = "About", BodyHtml = "<p>Old text</p>", Status = PublishStatus.Published }, Ct));
        await NextPoll();
    }

    /// <summary>Until everything done before is noticed.</summary>
    private static Task NextPoll() => Task.Delay(TimeSpan.FromSeconds(3), Ct);

    private async Task Do<TService>(Func<TService, Task<Result>> action)
        where TService : notnull
    {
        await using var scope = site.App.Services.CreateAsyncScope();
        using var _ = scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(_tenant);
        (await action(scope.ServiceProvider.GetRequiredService<TService>())).Error.ShouldBeNull();
    }

    private async Task<Guid> ProductId()
    {
        var id = Guid.Empty;
        await Change(async db => id = await db.Set<Orak.Modules.Shop.Domain.ShopProduct>().Select(p => p.Id).SingleAsync(Ct));
        return id;
    }

    private Task EditProduct(Action<ShopProductInput> change) => Do<ShopProductService>(async s =>
    {
        var id = await ProductId();
        var input = (await s.GetAsync(id, Ct)).Value;
        change(input);
        return await s.SaveAsync(id, input, Ct);
    });

    private Task EditCategory(Action<ShopCategoryInput> change) => Do<ShopCategoryService>(async s =>
    {
        var id = (await s.ListAsync(Ct)).Value[0].Id;
        var input = (await s.GetAsync(id, Ct)).Value;
        change(input);
        return await s.SaveAsync(id, input, Ct);
    });

    private async Task Publish(Guid tenant)
    {
        await using var scope = site.App.Services.CreateAsyncScope();
        using var _ = scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(tenant);
        scope.ServiceProvider.GetRequiredService<ICacheInvalidationPublisher>().Publish(CacheTags.Pages);
        await scope.ServiceProvider.GetRequiredService<OrakDbContext>().SaveChangesAsync(Ct);
    }

    private async Task<int> Rows(Guid tenant)
    {
        await using var scope = site.App.Services.CreateAsyncScope();
        using var _ = scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(tenant);
        return await scope.ServiceProvider.GetRequiredService<OrakDbContext>().Set<CacheInvalidation>().CountAsync(Ct);
    }

    private sealed class NoStore : IOutputCacheStore
    {
        public ValueTask EvictByTagAsync(string tag, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask<byte[]?> GetAsync(string key, CancellationToken cancellationToken) => ValueTask.FromResult<byte[]?>(null);

        public ValueTask SetAsync(string key, byte[] value, string[]? tags, TimeSpan validFor, CancellationToken cancellationToken) =>
            ValueTask.CompletedTask;
    }

    /// <summary>A SuperAdmin, without the sign-in.</summary>
    private sealed class Everything : IPermissionGuard
    {
        public Result Require(Permission permission) => Result.Success();

        public bool IsAllowed(Permission permission) => true;
    }
}
