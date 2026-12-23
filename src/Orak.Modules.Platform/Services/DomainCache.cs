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

    private readonly Lock _lock = new();
    private long _version;

    /// <summary>To be read before a lookup and given to <see cref="Set"/> with its answer.</summary>
    public long Version => Interlocked.Read(ref _version);

    public bool TryGet(string host, out TenantInfo? tenant) => _entries.TryGetValue(host, out tenant);

    /// <summary>Keeps the answer, unless a tenant was forgotten since the lookup began: it may be the old one.</summary>
    public void Set(string host, TenantInfo? tenant, long version)
    {
        lock (_lock)
        {
            if (version != _version)
            {
                return;
            }

            _entries.Set(host, tenant, new MemoryCacheEntryOptions
            {
                Size = 1,
                AbsoluteExpirationRelativeToNow = tenant is null ? UnknownFor : FoundFor,
            });
        }
    }

    /// <summary>A host that was unknown until now is not among them; it is asked about again soon anyway.</summary>
    public void Forget(Guid tenantId)
    {
        lock (_lock)
        {
            Interlocked.Increment(ref _version);
            foreach (var host in _entries.Keys)
            {
                if (_entries.TryGetValue(host, out TenantInfo? tenant) && tenant?.Id == tenantId)
                {
                    _entries.Remove(host);
                }
            }
        }
    }

    public void Dispose() => _entries.Dispose();

    private sealed class Clock(TimeProvider timeProvider) : ISystemClock
    {
        public DateTimeOffset UtcNow => timeProvider.GetUtcNow();
    }
}
