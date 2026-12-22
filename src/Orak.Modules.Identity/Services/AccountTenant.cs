using Orak.Modules.Identity.Domain;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Identity.Services;

internal static class AccountTenant
{
    /// <returns>False while the tenant of the account is suspended or archived (F-PLT-05).</returns>
    public static async Task<bool> IsOpenAsync(ApplicationUser user, ITenantDirectory tenants, CancellationToken ct) =>
        user.TenantId is not { } tenantId
        || await tenants.FindAsync(tenantId, ct) is not { Status: TenantStatus.Suspended or TenantStatus.Archived };
}
