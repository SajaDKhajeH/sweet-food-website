using System.Collections.Concurrent;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Orak.Persistence;
using Orak.Persistence.Tenancy;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Public;

namespace Orak.IntegrationTests;

/// <summary>What the data of a tenant cache may be used for, and until when (ADR-0022). Without a database.</summary>
[Trait("Feature", "F-PUB-07")]
public sealed class TenantCacheTests : IDisposable
{
    private readonly FakeTimeProvider _clock = new(TimeProvider.System.GetUtcNow());
    private readonly ServiceProvider _services;
    private readonly TenantContext _tenant = new();
    private int _reads;

    public TenantCacheTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHybridCache();
        _services = services.BuildServiceProvider();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _services.Dispose();

    [Fact]
    public async Task SecondReading_ComesFromTheMemory()
    {
        var cache = Cache(Pages());
        using var _ = _tenant.BeginScope(Guid.CreateVersion7());

        (await Read(cache)).ShouldBe("read 1");
        (await Read(cache)).ShouldBe("read 1");
        (await Read(cache, "another")).ShouldBe("read 2");
    }

    [Fact]
    public async Task Tenants_NeverGetWhatWasReadForAnother()
    {
        var cache = Cache(Pages());
        var (first, second) = (Guid.CreateVersion7(), Guid.CreateVersion7());

        using (_tenant.BeginScope(first))
        {
            (await Read(cache)).ShouldBe("read 1");
        }

        using (_tenant.BeginScope(second))
        {
            (await Read(cache)).ShouldBe("read 2");
        }

        using (_tenant.BeginScope(first))
        {
            (await Read(cache)).ShouldBe("read 1");
        }
    }

    [Fact]
    public async Task Change_ForgetsTheDataOfThatTenantOnly()
    {
        var pages = Pages();
        var cache = Cache(pages);
        var (changed, other) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        foreach (var tenant in new[] { changed, other })
        {
            using var _ = _tenant.BeginScope(tenant);
            await Read(cache);
        }

        await pages.ForgetAsync(changed);
        _clock.Advance(TimeSpan.FromSeconds(2));
        pages.SetUpToDate(_clock.GetTimestamp());

        using (_tenant.BeginScope(changed))
        {
            (await Read(cache)).ShouldBe("read 3");
            (await Read(cache)).ShouldBe("read 3");
        }

        using (_tenant.BeginScope(other))
        {
            (await Read(cache)).ShouldBe("read 2");
        }
    }

    [Fact]
    public async Task ReadingThatBeganBeforeAChange_IsNotKept()
    {
        var pages = Pages();
        var cache = Cache(pages);
        var tenant = Guid.CreateVersion7();
        using var _ = _tenant.BeginScope(tenant);

        var old = await cache.GetOrReadAsync(
            "name",
            async _ =>
            {
                _clock.Advance(TimeSpan.FromSeconds(2));
                await pages.ForgetAsync(tenant);
                _clock.Advance(TimeSpan.FromSeconds(2));
                return "old";
            },
            Ct);

        old.ShouldBe("old");
        (await Read(cache)).ShouldBe("read 1");
    }

    [Fact]
    public async Task Nothing_IsNotRemembered()
    {
        var cache = Cache(Pages());
        using var _ = _tenant.BeginScope(Guid.CreateVersion7());

        (await cache.GetOrReadAsync("name", _ => Task.FromResult<string?>(null), Ct)).ShouldBeNull();
        (await cache.GetOrReadAsync<string?>("name", _ => Task.FromResult<string?>("found"), Ct)).ShouldBe("found");
    }

    [Fact]
    public async Task WithoutNewsOrTenantOrSwitchedOff_EverythingIsRead()
    {
        var pages = Pages();
        var cache = Cache(pages);
        (await Read(cache)).ShouldBe("read 1");
        (await Read(cache)).ShouldBe("read 2", "there is no tenant");

        using var _ = _tenant.BeginScope(Guid.CreateVersion7());
        var off = Cache(Pages(isOn: false));
        (await Read(off)).ShouldBe("read 3");
        (await Read(off)).ShouldBe("read 4", "it is switched off");

        (await Read(cache)).ShouldBe("read 5");
        _clock.Advance(PageCache.TrustedFor + TimeSpan.FromSeconds(1));
        (await Read(cache)).ShouldBe("read 6", "nobody knows what has changed");
        pages.SetUpToDate(_clock.GetTimestamp());
        (await Read(cache)).ShouldBe("read 5");
    }

    [Fact]
    public async Task OutsideThePublicApp_EverythingIsRead()
    {
        var services = new ServiceCollection();
        services.AddOrakPersistence();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var cache = scope.ServiceProvider.GetRequiredService<ITenantCache>();

        (await Read(cache)).ShouldBe("read 1");
        (await Read(cache)).ShouldBe("read 2");
    }

    [Fact]
    public async Task ValueThatCannotBeReadBack_IsReadAgain()
    {
        var shared = new SharedStore();
        await using var one = new ServiceCollection().AddSingleton<IDistributedCache>(shared).AddHybridCache().Services.BuildServiceProvider();
        await using var two = new ServiceCollection().AddSingleton<IDistributedCache>(shared).AddHybridCache().Services.BuildServiceProvider();
        using var _ = _tenant.BeginScope(Guid.CreateVersion7());
        async Task<int> Count(IServiceProvider server) => (await Cache(server, Pages()).GetOrReadAsync<IReadOnlySet<int>>(
            "set", _ => Task.FromResult<IReadOnlySet<int>>(new HashSet<int>(Enumerable.Range(0, ++_reads))), Ct)).Count;

        (await Count(one)).ShouldBe(1);
        shared.Values.ShouldHaveSingleItem();
        (await Count(two)).ShouldBe(2);
    }

    private Task<string> Read(ITenantCache cache, string name = "name") =>
        cache.GetOrReadAsync(name, _ => Task.FromResult($"read {++_reads}"), Ct);

    private TenantCache Cache(PageCache pages) => Cache(_services, pages);

    private TenantCache Cache(IServiceProvider services, PageCache pages) =>
        new(services.GetRequiredService<HybridCache>(), pages, _tenant, _clock, NullLogger<TenantCache>.Instance);

    private PageCache Pages(bool isOn = true)
    {
        var features = new FeatureOptions();
        features.Switches[PageCache.DataFeature] = isOn;
        var pages = new PageCache(new NoStore(), Options.Create(features), _clock);
        pages.SetUpToDate(_clock.GetTimestamp());
        return pages;
    }

    private sealed class NoStore : IOutputCacheStore
    {
        public ValueTask EvictByTagAsync(string tag, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask<byte[]?> GetAsync(string key, CancellationToken cancellationToken) => ValueTask.FromResult<byte[]?>(null);

        public ValueTask SetAsync(string key, byte[] value, string[]? tags, TimeSpan validFor, CancellationToken cancellationToken) =>
            ValueTask.CompletedTask;
    }

    private sealed class SharedStore : IDistributedCache
    {
        public ConcurrentDictionary<string, byte[]> Values { get; } = new();

        public byte[]? Get(string key) => Values.GetValueOrDefault(key);

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => Task.FromResult(Get(key));

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => Values[key] = value;

        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
        {
            Set(key, value, options);
            return Task.CompletedTask;
        }

        public void Refresh(string key)
        {
        }

        public Task RefreshAsync(string key, CancellationToken token = default) => Task.CompletedTask;

        public void Remove(string key) => Values.TryRemove(key, out _);

        public Task RemoveAsync(string key, CancellationToken token = default)
        {
            Remove(key);
            return Task.CompletedTask;
        }
    }
}
