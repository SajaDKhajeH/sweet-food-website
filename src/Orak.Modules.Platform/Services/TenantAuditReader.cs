using Microsoft.EntityFrameworkCore;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform.Services;

/// <summary>
/// What people did in the owner's own site (F-PLT-10). The log is outside the tenant query filter, so the query names the
/// tenant.
/// </summary>
public sealed class TenantAuditReader(OrakDbContext db, ITenantContext tenantContext, IPermissionGuard guard, TimeProvider clock)
{
    public const int PageSize = AuditRows.PageSize;

    /// <param name="userId">Who did it, or the account it was done to; null for everybody.</param>
    /// <param name="period">When it happened.</param>
    /// <param name="page">Counted from 1.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The newest first, without what the system did by itself and what the platform decided about the tenant.</returns>
    public async Task<Result<AuditPage>> ListAsync(Guid? userId, AuditPeriod period, int page, CancellationToken ct)
    {
        if (guard.Require(Permission.ViewTenantAuditLog) is { IsSuccess: false } denied)
        {
            return Result.Failure<AuditPage>(denied.Error!);
        }

        // Without a tenant the query would match what belongs to none.
        var tenantId = tenantContext.TenantId ?? throw new TenantIsolationException("The log of a tenant needs a tenant.");
        var entries = db.Set<AuditLog>().AsNoTracking()
            .Where(a => a.TenantId == tenantId
                && a.EntityType != nameof(Tenant)
                && (a.ActorUserId != null || a.EntityType == AuditRows.AccountEntity));
        if (userId is { } user)
        {
            entries = entries.Where(a => a.ActorUserId == user || (a.EntityId == user && a.EntityType == AuditRows.AccountEntity));
        }

        return Result.Success(await AuditRows.ReadAsync(db, entries, period, page, clock.GetUtcNow(), ct));
    }
}
