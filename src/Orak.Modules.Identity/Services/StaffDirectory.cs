using Microsoft.EntityFrameworkCore;
using Orak.Modules.Identity.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Identity.Services;

// Accounts are outside the tenant query filter, so the query names the tenant.
internal sealed class StaffDirectory(OrakDbContext db, ITenantContext tenantContext) : IStaffDirectory
{
    public async Task<IReadOnlyList<StaffMember>> ListAsync(CancellationToken ct) => tenantContext.TenantId is not { } tenantId
        ? []
        : await db.Set<ApplicationUser>().AsNoTracking()
            .Where(u => u.TenantId == tenantId && u.IsActive)
            .OrderBy(u => u.DisplayName).ThenBy(u => u.Id)
            .Select(u => new StaffMember(u.Id, u.DisplayName, u.UserName!))
            .ToListAsync(ct);
}
