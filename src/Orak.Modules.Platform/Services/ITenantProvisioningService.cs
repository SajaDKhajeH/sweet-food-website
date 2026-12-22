using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform.Services;

/// <summary>
/// Creates a tenant with everything it needs to be used (MULTITENANCY.md §8). Performs no authorization: the operator
/// CLI is its only caller so far.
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
}
