using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Time;

namespace Orak.Modules.Platform.Services;

/// <summary>Reads one page of entries that the caller has chosen. Performs no authorization.</summary>
internal static class AuditRows
{
    public const int PageSize = 25;

    /// <summary>The canonical name of an account, which belongs to Identity (DOMAIN-MODEL.md §3.1).</summary>
    public const string AccountEntity = "ApplicationUser";

    /// <returns>The newest first.</returns>
    public static async Task<AuditPage> ReadAsync(
        OrakDbContext db, IQueryable<AuditLog> entries, AuditPeriod period, int page, DateTimeOffset now, CancellationToken ct)
    {
        if (period != AuditPeriod.All)
        {
            var from = TehranTime.StartOf(TehranTime.DayOf(now).AddDays(1 - (int)period));
            entries = entries.Where(a => a.At >= from);
        }

        var total = await entries.CountAsync(ct);
        var skip = (Math.Max(page, 1) - 1L) * PageSize;
        if (skip >= total)
        {
            return new AuditPage([], total);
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
        return new AuditPage(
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
            total);
    }
}
