using Microsoft.EntityFrameworkCore;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Platform.Services;

internal sealed class TenantDirectory(OrakDbContext db, IVerticalCatalog verticals) : ITenantDirectory
{
    public Task<TenantInfo?> FindAsync(Guid tenantId, CancellationToken ct) => db.Set<Tenant>()
        .AsNoTracking()
        .Where(t => t.Id == tenantId)
        .Select(t => new TenantInfo(t.Id, t.Slug, t.Name, t.Vertical, t.Status, null, db.Set<TenantDomain>()
            .Where(d => d.TenantId == t.Id && d.IsPrimary && d.Status == DomainStatus.Active)
            .Select(d => d.Hostname)
            .FirstOrDefault()))
        .SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<Guid>> ListAsync(VerticalModule module, CancellationToken ct)
    {
        var with = verticals.ListWith(module);
        return await db.Set<Tenant>()
            .Where(t => with.Contains(t.Vertical))
            .OrderBy(t => t.Id)
            .Select(t => t.Id)
            .ToListAsync(ct);
    }
}
