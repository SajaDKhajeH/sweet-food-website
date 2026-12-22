using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform.Services;

/// <summary>Finds the tenant of a public host (ADR-0003).</summary>
public interface IDomainResolver
{
    /// <param name="host">The request's own host. Never a forwarded one.</param>
    /// <returns>The tenant, whatever its status except archived; null for any host that serves no tenant.</returns>
    Task<TenantInfo?> ResolveAsync(string? host, CancellationToken ct);

    /// <summary>Makes the next request of each host of this tenant ask the database again.</summary>
    void Forget(Guid tenantId);
}
