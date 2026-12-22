using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform.Services;

/// <summary>
/// Creates a tenant with everything it needs to be used (MULTITENANCY.md §8). Performs no authorization: the operator
/// CLI calls it directly, the CMS only through <see cref="TenantManagement"/>.
/// </summary>
public interface ITenantProvisioningService
{
    /// <returns>The new tenant, in setup, or why nothing at all was created.</returns>
    Task<Result<ProvisionedTenant>> ProvisionAsync(
        string name,
        string slug,
        Vertical vertical,
        string ownerName,
        string ownerMobile,
        CancellationToken ct);

    /// <summary>Whether a new tenant could have this slug now; <see cref="ProvisionAsync"/> asks again.</summary>
    /// <returns>The host its site would have.</returns>
    Task<Result<string>> CheckSlugAsync(string? slug, CancellationToken ct);
}
