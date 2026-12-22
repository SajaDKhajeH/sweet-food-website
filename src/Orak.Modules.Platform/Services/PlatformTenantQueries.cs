using Microsoft.EntityFrameworkCore;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Platform.Services;

/// <summary>Reads across tenants, for the SuperAdmin only (MULTITENANCY.md §4).</summary>
public sealed class PlatformTenantQueries(OrakDbContext db, IPermissionGuard guard)
{
    public const int PageSize = 25;

    /// <param name="filter">What to show.</param>
    /// <param name="page">Counted from 1.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The newest first, archived ones after all others.</returns>
    public async Task<Result<TenantPage>> ListAsync(TenantFilter filter, int page, CancellationToken ct)
    {
        if (guard.Require(Permission.ManagePlatform) is { IsSuccess: false } denied)
        {
            return Result.Failure<TenantPage>(denied.Error!);
        }

        var tenants = db.Set<Tenant>().AsNoTracking();
        if (filter.Vertical is { } vertical)
        {
            tenants = tenants.Where(t => t.Vertical == vertical);
        }

        if (filter.Status is { } status)
        {
            tenants = tenants.Where(t => t.Status == status);
        }

        var search = PersianText.Normalize(filter.Search);
        if (search.Length > 0)
        {
            var host = search.ToLowerInvariant();
            tenants = tenants.Where(t => t.Name.Contains(search)
                || t.Slug.Contains(host)
                || db.Set<TenantDomain>().Any(d => d.TenantId == t.Id && d.Hostname.Contains(host)));
        }

        var total = await tenants.CountAsync(ct);
        var skip = (Math.Max(page, 1) - 1L) * PageSize;
        if (skip >= total)
        {
            return Result.Success(new TenantPage([], total));
        }

        var items = await tenants
            .OrderBy(t => t.Status == TenantStatus.Archived).ThenByDescending(t => t.CreatedAt).ThenBy(t => t.Id)
            .Skip((int)skip).Take(PageSize)
            .Select(t => new TenantItem(
                t.Id,
                t.Name,
                db.Set<TenantDomain>().Where(d => d.TenantId == t.Id && d.IsPrimary).Select(d => d.Hostname).FirstOrDefault()
                    ?? t.Slug,
                t.Vertical,
                t.Status,
                t.CreatedAt))
            .ToListAsync(ct);
        return Result.Success(new TenantPage(items, total));
    }

    public async Task<Result<TenantFile>> GetAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.ManagePlatform) is { IsSuccess: false } denied)
        {
            return Result.Failure<TenantFile>(denied.Error!);
        }

        if (await db.Set<Tenant>().AsNoTracking().SingleOrDefaultAsync(t => t.Id == id, ct) is not { } tenant)
        {
            return Result.Failure<TenantFile>(PlatformErrors.TenantNotFound);
        }

        var domains = await db.Set<TenantDomain>().AsNoTracking()
            .Where(d => d.TenantId == id)
            .OrderByDescending(d => d.IsPrimary).ThenBy(d => d.Hostname)
            .Select(d => new TenantFileDomain(d.Hostname, d.IsPrimary, d.Status == DomainStatus.Active))
            .ToListAsync(ct);
        return Result.Success(new TenantFile(
            tenant.Id,
            tenant.Name,
            tenant.Slug,
            tenant.Vertical,
            tenant.Status,
            tenant.SuspendedReason,
            tenant.CreatedAt,
            tenant.ActivatedAt,
            domains));
    }
}
