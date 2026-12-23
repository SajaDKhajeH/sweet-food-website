using Microsoft.Extensions.Caching.Hybrid;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Tenancy;

namespace Orak.Web.Public;

/// <summary>
/// In the memory of the app and, when there is one, in Redis (ADR-0022). What is out of date is not removed but recognized
/// by the moment it was read, so it does not matter which server wrote it, or how late.
/// </summary>
internal sealed class TenantCache(
    HybridCache cache, PageCache pages, ITenantContext tenantContext, TimeProvider clock, ILogger<TenantCache> logger) : ITenantCache
{
    /// <summary>Only for the case that a change is not noticed.</summary>
    internal static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private static readonly HybridCacheEntryOptions Write = new() { Expiration = Lifetime, LocalCacheExpiration = Lifetime };

    // The cache is not asked to read by itself: it lets requests share a reading that began before a change.
    private static readonly HybridCacheEntryOptions Look = new()
    {
        Flags = HybridCacheEntryFlags.DisableUnderlyingData
            | HybridCacheEntryFlags.DisableLocalCacheWrite
            | HybridCacheEntryFlags.DisableDistributedCacheWrite,
    };

    // What another version of the app has written may look different.
    private static readonly string Build = BuildOf(typeof(TenantCache).Assembly);

    public async Task<T> GetOrReadAsync<T>(string name, Func<CancellationToken, Task<T>> read, CancellationToken ct)
    {
        if (!pages.KeepsData || tenantContext.TenantId is not { } tenant)
        {
            return await read(ct);
        }

        var key = $"{Build}:{tenant:N}:{name}";
        var found = await FindAsync<T>(key, ct);
        if (found is not null && pages.IsStillTrue(tenant, found.ReadAt))
        {
            return found.Value;
        }

        var readAt = clock.GetUtcNow();
        var value = await read(ct);
        if (value is not null && pages.IsStillTrue(tenant, readAt))
        {
            await KeepAsync(key, new TenantCacheEntry<T>(readAt, value), ct);
        }

        return value;
    }

    // Redis that does not answer is no error here: the cache itself goes on without it. A value that cannot be turned into
    // JSON or back is one, and must not cost the visitor the page.
    private async Task<TenantCacheEntry<T>?> FindAsync<T>(string key, CancellationToken ct)
    {
        try
        {
            return await cache.GetOrCreateAsync(
                key, static _ => ValueTask.FromResult<TenantCacheEntry<T>?>(null), Look, cancellationToken: ct);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Kept data {CacheKey} cannot be read", key);
            return null;
        }
    }

    private async Task KeepAsync<T>(string key, TenantCacheEntry<T> entry, CancellationToken ct)
    {
        try
        {
            await cache.SetAsync(key, entry, Write, cancellationToken: ct);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Data {CacheKey} cannot be kept", key);
        }
    }

    private static string BuildOf(System.Reflection.Assembly app)
    {
        var parts = app.GetReferencedAssemblies().Where(a => a.Name!.StartsWith("Orak.", StringComparison.Ordinal))
            .OrderBy(a => a.Name, StringComparer.Ordinal).Select(System.Reflection.Assembly.Load).Append(app)
            .Select(a => a.ManifestModule.ModuleVersionId.ToString("N"));
        return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(string.Concat(parts))))[..12];
    }
}
