using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Time;

namespace Orak.Modules.Platform.Services;

/// <summary>The audit log of the whole platform, for the SuperAdmin only (F-PLT-07).</summary>
public sealed class AuditLogReader(OrakDbContext db, IPermissionGuard guard, TimeProvider clock)
{
    public const int PageSize = 25;

    // The canonical name of an account, which belongs to Identity (DOMAIN-MODEL.md §3.1).
    private const string AccountEntity = "ApplicationUser";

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
            entries = entries.Where(a => a.ActorUserId == user || (a.EntityId == user && a.EntityType == AccountEntity));
        }

        if (!string.IsNullOrEmpty(filter.Action))
        {
            entries = entries.Where(a => a.Action == filter.Action);
        }

        if (filter.Period != AuditPeriod.All)
        {
            var from = TehranTime.StartOf(TehranTime.DayOf(clock.GetUtcNow()).AddDays(1 - (int)filter.Period));
            entries = entries.Where(a => a.At >= from);
        }

        var total = await entries.CountAsync(ct);
        var skip = (Math.Max(page, 1) - 1L) * PageSize;
        if (skip >= total)
        {
            return Result.Success(new AuditPage([], total));
        }

        var rows = await entries
            .OrderByDescending(a => a.At).ThenByDescending(a => a.Id)
            .Skip((int)skip).Take(PageSize)
            .Select(a => new
            {
                Entry = a,
                TenantName = db.Set<Tenant>().Where(t => t.Id == a.TenantId).Select(t => t.Name).FirstOrDefault(),
            })
            .ToListAsync(ct);
        return Result.Success(new AuditPage(
            [
                .. rows.Select(r => new AuditItem(
                    r.Entry.Id,
                    r.Entry.At,
                    r.Entry.Action,
                    r.Entry.ActorUserId,
                    r.Entry.EntityType == AccountEntity ? r.Entry.EntityId : null,
                    r.Entry.TenantId,
                    r.TenantName,
                    JsonSerializer.Deserialize(r.Entry.DetailsJson, AuditJsonContext.Default.IReadOnlyDictionaryStringString)!)),
            ],
            total));
    }
}
