using Microsoft.EntityFrameworkCore;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform.Services;

internal sealed class DomainResolver(OrakDbContext db, DomainCache cache, PlatformHosts platformHosts) : IDomainResolver
{
    public async Task<TenantInfo?> ResolveAsync(string? host, CancellationToken ct)
    {
        if (HostName.Normalize(host) is not { } hostname || !platformHosts.CanLeadToTenant(hostname))
        {
            return null;
        }

        if (cache.TryGet(hostname, out var cached))
        {
            return cached;
        }

        var version = cache.Version;
        var tenant = await (
            from domain in db.Set<TenantDomain>().AsNoTracking()
            join owner in db.Set<Tenant>() on domain.TenantId equals owner.Id
            where domain.Hostname == hostname
                && domain.Status == DomainStatus.Active
                && owner.Status != TenantStatus.Archived
            select new TenantInfo(
                owner.Id,
                owner.Slug,
                owner.Name,
                owner.Vertical,
                owner.Status,
                null,
                db.Set<TenantDomain>()
                    .Where(d => d.TenantId == owner.Id && d.IsPrimary && d.Status == DomainStatus.Active)
                    .Select(d => d.Hostname)
                    .FirstOrDefault()))
            .SingleOrDefaultAsync(ct);

        cache.Set(hostname, tenant, version);
        return tenant;
    }

    public void Forget(Guid tenantId) => cache.Forget(tenantId);
}
