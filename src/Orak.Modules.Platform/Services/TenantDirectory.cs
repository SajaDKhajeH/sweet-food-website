using Microsoft.EntityFrameworkCore;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform.Services;

internal sealed class TenantDirectory(OrakDbContext db) : ITenantDirectory
{
    public Task<TenantInfo?> FindAsync(Guid tenantId, CancellationToken ct) => db.Set<Tenant>()
        .AsNoTracking()
        .Where(t => t.Id == tenantId)
        .Select(t => new TenantInfo(t.Id, t.Slug, t.Name, t.Vertical, t.Status, null))
        .SingleOrDefaultAsync(ct);
}
