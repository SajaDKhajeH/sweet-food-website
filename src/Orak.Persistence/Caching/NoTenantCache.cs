using Orak.SharedKernel.Caching;

namespace Orak.Persistence.Caching;

/// <summary>For a host that remembers nothing, so that whoever changes something sees it at once.</summary>
internal sealed class NoTenantCache : ITenantCache
{
    public Task<T> GetOrReadAsync<T>(string name, Func<CancellationToken, Task<T>> read, CancellationToken ct) => read(ct);
}
