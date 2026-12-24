using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orak.Modules.Content.Services;
using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Public;
using Testcontainers.Redis;

namespace Orak.IntegrationTests;

/// <summary>The data that the public site keeps between pages, in its memory or in Redis (ADR-0022).</summary>
public sealed partial class ShopSiteTests
{
    /// <summary>Not kept as a page, because of the search, but made of everything that is kept as data.</summary>
    private const string SearchPath = "/shop?q=velvet&color=Blue";

    [Fact]
    [Trait("Feature", "F-PUB-07")]
    public async Task KeptData_NextPageNeedsFewerQueriesAndLooksTheSame()
    {
        await UseCachedShop();
        await Settled();

        var withIt = await Queries(SearchPath);
        var before = site.Commands.Count;
        var expected = await site.Client.GetStringAsync(_address + SearchPath, Ct);

        withIt.ShouldBeLessThan(site.Commands.Count - before - 8);
        (await Html(SearchPath)).ShouldBe(expected);
    }

    [Fact]
    [Trait("Feature", "F-PUB-07")]
    [Trait("Feature", "F-SHP-45")]
    public async Task KeptData_IsNeverUsedForWhatSomebodyPays()
    {
        await UseCachedShop();
        await EnableOrdering();
        await Discount(i => i.Percent = "20");
        await Settled();
        (await Html(SearchPath)).ShouldContain("<strong>۱۴۸٬۰۰۰</strong>");

        // Behind the back of the site, which so cannot know that its data is old.
        await Change(db => db.Set<Discount>().ExecuteUpdateAsync(s => s.SetProperty(d => d.Value, 50m), Ct));

        (await Html(SearchPath)).ShouldContain("<strong>۱۴۸٬۰۰۰</strong>");
        Sums(await Read("/cart", $"{await Variant("velvet", "Blue"):N}-2")).ShouldContain("جمع سبد: ۱۸۴٬۰۰۰ تومان");
    }

    [Fact]
    [Trait("Feature", "F-PUB-07")]
    public async Task KeptData_AnnouncementEndsByTheClock()
    {
        await UseCachedShop();
        await Change(db => db.Set<Orak.Modules.Content.Domain.SiteSettings>().ExecuteUpdateAsync(
            s => s.SetProperty(x => x.AnnouncementText, "Closed today")
                .SetProperty(x => x.AnnouncementEndsAt, TimeProvider.System.GetUtcNow().AddSeconds(8)),
            Ct));
        await Publish(_tenant);
        await Settled();
        (await Html(SearchPath)).ShouldContain("Closed today");

        await Eventually(async () => !(await Html(SearchPath)).Contains("Closed today", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Feature", "F-PUB-07")]
    [Trait("Feature", "F-MED-05")]
    public async Task KeptData_DeletedImageIsGoneSoon()
    {
        await UseCachedShop();
        var image = await AddImage();
        await Settled();
        var path = $"/media/{image}/thumb";
        (await Status(path)).ShouldBe(HttpStatusCode.OK);
        (await Queries(path)).ShouldBe(0);
        var other = await AddTenant(Vertical.FabricShop);
        (await _client.GetAsync(other.Address + path, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await Do<IMediaLibrary>(async s => await s.DeleteAsync(image, Ct));

        await Eventually(async () => await Status(path) == HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Feature", "F-PUB-07")]
    public async Task Redis_IsSharedByServersAndTheSiteLivesWithoutIt()
    {
        await using var redis = new RedisBuilder("redis:7.4-alpine").Build();
        await redis.StartAsync(Ct);
        await UseCachedShop();
        await Discount(i => i.Percent = "20");
        await InTenant(s => s.GetRequiredService<ShopSettingsService>()
            .SaveAsync(new ShopSettingsInput { ENamadId = "12345", ENamadCode = "AbC9" }, Ct));
        await Change(async db =>
        {
            var guide = new LengthGuide();
            guide.Apply(isShown: true, LengthGuideNumbers.First.ToJson());
            db.Add(guide);
            await db.SaveChangesAsync(Ct);
        });
        var image = await AddImage();
        string[] paths = [SearchPath, "/shop/p/velvet", "/", "/p/about", $"/media/{image}/thumb"];
        await using var first = Server(redis.GetConnectionString());
        await using var second = Server(redis.GetConnectionString());
        await using var none = Server(null);
        var (one, two, plain) = (Client(first), Client(second), Client(none));
        await one.GetAsync(_address + "/none", Ct);
        await two.GetAsync(_address + "/none", Ct);
        await Settled();

        foreach (var path in paths)
        {
            var expected = await plain.GetByteArrayAsync(_address + path, Ct);
            var before = site.Commands.Count;
            (await one.GetByteArrayAsync(_address + path, Ct)).ShouldBe(expected, path);
            (await one.GetByteArrayAsync(_address + path, Ct)).ShouldBe(expected, path);
            var both = site.Commands.Count - before;

            // It has read nothing itself yet, so this comes out of Redis: no more queries than the second time above.
            before = site.Commands.Count;
            (await two.GetByteArrayAsync(_address + path, Ct)).ShouldBe(expected, path);
            var shared = site.Commands.Count - before;
            before = site.Commands.Count;
            await one.GetByteArrayAsync(_address + path, Ct);
            shared.ShouldBe(site.Commands.Count - before, path);

            // The other pages show mostly what the first one has read already.
            (path != SearchPath || shared * 2 < both).ShouldBeTrue(path);
        }

        // A change is seen by both, whoever writes to Redis first.
        await EditCategory(c => c.Name = "Renamed");
        foreach (var client in new[] { one, two })
        {
            await Eventually(async () => (await client.GetStringAsync(_address + SearchPath, Ct)).Contains("Renamed", StringComparison.Ordinal));
        }

        await redis.StopAsync(Ct);
        await EditCategory(c => c.Name = "Without");
        foreach (var client in new[] { one, two })
        {
            await Eventually(async () => (await client.GetStringAsync(_address + SearchPath, Ct)).Contains("Without", StringComparison.Ordinal));
        }

        // One that starts while it is down.
        await using var third = Server("127.0.0.1:1");
        (await Client(third).GetStringAsync(_address + SearchPath, Ct)).ShouldContain("Without");

        static HttpClient Client(WebApplicationFactory<PublicHost> server) =>
            server.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
    }

    [Fact]
    [Trait("Feature", "F-PUB-07")]
    public void Redis_WrongConnectionString_StopsTheStart()
    {
        using var app = Server("localhost:6379,nonsense=1");

        Should.Throw<Exception>(() => app.Services).ToString().ShouldContain("Cache:Redis");
    }

    /// <summary>A server of the public site that keeps data, but no pages.</summary>
    private WebApplicationFactory<PublicHost> Server(string? redis) =>
        site.App.WithWebHostBuilder(builder => builder
            .UseSetting("Features:DataCache", "true")
            .UseSetting("Storage:Root", site.StorageRoot)
            .UseSetting("Cache:Redis", redis ?? string.Empty)
            .ConfigureTestServices(services => services.AddSingleton(TimeProvider.System)));

    /// <summary>Until what was changed is noticed and what is read from now on is kept.</summary>
    private static Task Settled() => Task.Delay(TimeSpan.FromSeconds(4.5), Ct);
}
