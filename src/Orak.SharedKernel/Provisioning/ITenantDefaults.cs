using Orak.SharedKernel.Tenancy;

namespace Orak.SharedKernel.Provisioning;

/// <summary>What a module stores for every new tenant, whatever its vertical.</summary>
public interface ITenantDefaults
{
    /// <summary>
    /// Adds rows of the tenant in the current <see cref="ITenantContext"/> to the scope's <c>OrakDbContext</c>.
    /// Provisioning saves them.
    /// </summary>
    void Add(string businessName, string ownerMobile);
}
