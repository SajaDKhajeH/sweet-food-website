namespace Orak.SharedKernel.Tenancy;

/// <summary>
/// Looks a tenant up for the modules that establish a tenant context and may not reference Platform
/// (ARCHITECTURE.md §3.1). The id must come from a trusted source, never from a caller's input.
/// </summary>
public interface ITenantDirectory
{
    Task<TenantInfo?> FindAsync(Guid tenantId, CancellationToken ct);
}
