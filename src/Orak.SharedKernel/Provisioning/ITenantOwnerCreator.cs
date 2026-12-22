using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;

namespace Orak.SharedKernel.Provisioning;

/// <summary>Creates the first account of a new tenant; implemented by Identity for the provisioning of Platform.</summary>
public interface ITenantOwnerCreator
{
    /// <summary>
    /// Adds an owner to the tenant in the current <see cref="ITenantContext"/>. The caller owns the transaction.
    /// </summary>
    /// <returns>The temporary password, which is stored nowhere: it can only be passed on now.</returns>
    Task<Result<string>> CreateAsync(string mobile, string displayName, CancellationToken ct);
}
