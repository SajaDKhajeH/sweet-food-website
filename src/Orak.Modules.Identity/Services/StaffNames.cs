using Microsoft.EntityFrameworkCore;
using Orak.Modules.Identity.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Identity.Services;

// Accounts are outside the tenant query filter, so the query names the tenant.
internal sealed class StaffNames(OrakDbContext db, ITenantContext tenantContext) : IStaffNames
{
    public async Task<IReadOnlyDictionary<Guid, string>> FindAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct)
    {
        if (userIds.Count == 0 || tenantContext.TenantId is not { } tenantId)
        {
            return new Dictionary<Guid, string>();
        }

        return await db.Set<ApplicationUser>().AsNoTracking()
            .Where(u => u.TenantId == tenantId && userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);
    }
}
