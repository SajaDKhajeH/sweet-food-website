using Microsoft.EntityFrameworkCore;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Platform.Services;

/// <summary>The audit log of the whole platform, for the SuperAdmin only (F-PLT-07).</summary>
public sealed class AuditLogReader(OrakDbContext db, IPermissionGuard guard, TimeProvider clock)
{
    public const int PageSize = AuditRows.PageSize;

    /// <param name="filter">What to show.</param>
    /// <param name="page">Counted from 1.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The newest first.</returns>
    public async Task<Result<AuditPage>> ListAsync(AuditFilter filter, int page, CancellationToken ct)
    {
        if (guard.Require(Permission.ManagePlatform) is { IsSuccess: false } denied)
        {
            return Result.Failure<AuditPage>(denied.Error!);
        }

        var entries = db.Set<AuditLog>().AsNoTracking();
        var slug = PersianText.Normalize(filter.TenantSlug).ToLowerInvariant();
        if (slug.Length > 0)
        {
            entries = entries.Where(a => db.Set<Tenant>().Any(t => t.Slug == slug && t.Id == a.TenantId));
        }

        if (filter.UserId is { } user)
        {
            entries = entries.Where(a => a.ActorUserId == user || (a.EntityId == user && a.EntityType == AuditRows.AccountEntity));
        }

        if (!string.IsNullOrEmpty(filter.Action))
        {
            entries = entries.Where(a => a.Action == filter.Action);
        }

        return Result.Success(await AuditRows.ReadAsync(db, entries, filter.Period, page, clock.GetUtcNow(), ct));
    }
}
