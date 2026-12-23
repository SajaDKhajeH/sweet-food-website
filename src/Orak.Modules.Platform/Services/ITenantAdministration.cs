using Orak.SharedKernel.Results;

namespace Orak.Modules.Platform.Services;

/// <summary>
/// What an operator does to an existing tenant, named by its slug. Performs no authorization: only the operator CLI and
/// <see cref="TenantManagement"/>, which authorizes for the CMS, call it. The public app follows within the cache times of DOMAIN-MANAGEMENT.md §3.
/// </summary>
public interface ITenantAdministration
{
    /// <summary>Ends the setup: the site goes public.</summary>
    Task<Result> ActivateAsync(string slug, CancellationToken ct);

    /// <summary>
    /// Makes a host the primary address of the tenant and serves it at once. The operator vouches for the ownership
    /// that F-DOM-03 will verify, and for DNS and certificate. Earlier addresses keep working.
    /// </summary>
    /// <returns>The host as stored.</returns>
    Task<Result<string>> SetPrimaryDomainAsync(string slug, string host, CancellationToken ct);
}
