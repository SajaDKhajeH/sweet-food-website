using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Internal;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform.Services;

/// <summary>
/// Host lookups of this process, unknown hosts included. Anyone can send any host, so the number of entries is
/// bounded: when it is full, further hosts are looked up each time.
/// </summary>
internal sealed class DomainCache(TimeProvider timeProvider) : IDisposable
{
    internal const int MaxEntries = 10_000;

    internal static readonly TimeSpan FoundFor = TimeSpan.FromSeconds(60);
    internal static readonly TimeSpan UnknownFor = TimeSpan.FromSeconds(15);

    private readonly MemoryCache _entries = new(new MemoryCacheOptions
    {
        SizeLimit = MaxEntries,
        Clock = new Clock(timeProvider),
    });

    public bool TryGet(string host, out TenantInfo? tenant) => _entries.TryGetValue(host, out tenant);

    public void Set(string host, TenantInfo? tenant) => _entries.Set(host, tenant, new MemoryCacheEntryOptions
    {
        Size = 1,
        AbsoluteExpirationRelativeToNow = tenant is null ? UnknownFor : FoundFor,
    });

    /// <summary>A host that was unknown until now is not among them; it is asked about again soon anyway.</summary>
    public void Forget(Guid tenantId)
    {
        foreach (var host in _entries.Keys)
        {
            if (_entries.TryGetValue(host, out TenantInfo? tenant) && tenant?.Id == tenantId)
            {
                _entries.Remove(host);
            }
        }
    }

    public void Dispose() => _entries.Dispose();

    private sealed class Clock(TimeProvider timeProvider) : ISystemClock
    {
        public DateTimeOffset UtcNow => timeProvider.GetUtcNow();
    }
}
