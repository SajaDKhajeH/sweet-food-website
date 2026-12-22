using System.Collections.Concurrent;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.Options;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Tenancy;

namespace Orak.Web.Public;

/// <summary>
/// Which of the pages in the output cache are still true (ADR-0014). Each tenant has a version that is part of the key of
/// its pages: a page that was being made while something changed is kept under the old version, where nobody finds it.
/// </summary>
public sealed class PageCache(IOutputCacheStore store, IOptions<FeatureOptions> features, TimeProvider clock)
{
    /// <summary>The kill switch, <c>Features:PageCache</c>. On unless it is set to false.</summary>
    public const string Feature = "PageCache";

    /// <summary>Without news from the database for this long, nobody knows what is still true.</summary>
    internal static readonly TimeSpan TrustedFor = TimeSpan.FromSeconds(15);

    private readonly ConcurrentDictionary<Guid, long> _versions = new();
    private readonly bool _isEnabled = !features.Value.Switches.TryGetValue(Feature, out var isOn) || isOn;

    // A single long, so that it is read and written whole.
    private long _upToDateAt = long.MinValue;

    /// <summary>False: every page is made anew.</summary>
    public bool IsUsable => _isEnabled
        && Interlocked.Read(ref _upToDateAt) is var at and not long.MinValue
        && clock.GetElapsedTime(at) <= TrustedFor;

    public static string TagOf(Guid tenant) => $"tenant:{tenant:N}";

    public long VersionOf(Guid tenant) => _versions.GetValueOrDefault(tenant);

    /// <summary>Everything that changed before this moment was forgotten.</summary>
    /// <param name="timestamp">Of the clock, taken before the changes were read.</param>
    public void SetUpToDate(long timestamp) => Interlocked.Exchange(ref _upToDateAt, timestamp);

    /// <summary>For a change made by this very request, which so shows at once.</summary>
    public Task ForgetCurrentAsync(HttpContext context) =>
        ForgetAsync(context.RequestServices.GetRequiredService<ITenantContext>().TenantId!.Value);

    // Not cancelled: the change has happened.
    public async Task ForgetAsync(Guid tenant)
    {
        _versions.AddOrUpdate(tenant, 1, (_, version) => version + 1);

        // Nobody finds them any more, so this only frees their memory.
        await store.EvictByTagAsync(TagOf(tenant), CancellationToken.None);
    }
}
