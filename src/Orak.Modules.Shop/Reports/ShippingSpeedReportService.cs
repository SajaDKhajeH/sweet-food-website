using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Reports;

/// <summary>How fast orders are sent and which ones are late (CR-09). For the staff, who send them; it shows no money.</summary>
public sealed class ShippingSpeedReportService(OrakDbContext db, IPermissionGuard guard, TimeProvider clock)
{
    /// <summary>A paid order that is still here after this is late.</summary>
    public const int LateAfterDays = 2;

    private const int DayGroups = 4;

    public async Task<Result<ShippingSpeedReport>> GetAsync(ReportRange range, CancellationToken ct)
    {
        if (guard.Require(Permission.HandleOrders) is { IsSuccess: false } denied)
        {
            return Result.Failure<ShippingSpeedReport>(denied.Error!);
        }

        var times = await ReadTimesAsync(range, ct);
        var groups = new int[DayGroups];
        foreach (var time in times)
        {
            groups[Math.Clamp((int)Math.Ceiling(time.TotalDays) - 1, 0, DayGroups - 1)]++;
        }

        var late = clock.GetUtcNow().AddDays(-LateAfterDays);
        var waiting = await db.Set<Order>().AsNoTracking()
            .Where(o => (o.Status == OrderStatus.Paid || o.Status == OrderStatus.Preparing) && o.PaidAt < late)
            .OrderBy(o => o.PaidAt).ThenBy(o => o.Id)
            .Select(o => new WaitingOrder(o.Id, o.ReferenceCode, o.FullName, o.Status, o.PaidAt!.Value))
            .ToListAsync(ct);
        return Result.Success(new ShippingSpeedReport(
            range, times.Count, Average(times), Average(await ReadTimesAsync(range.Before(), ct)), groups, waiting));
    }

    private async Task<List<TimeSpan>> ReadTimesAsync(ReportRange range, CancellationToken ct)
    {
        var (start, end) = (range.Start, range.End);
        var shipped = await (
            from e in db.Set<OrderEvent>().AsNoTracking()
            where e.Kind == OrderEventKind.Shipped && e.CreatedAt >= start && e.CreatedAt < end
            join o in db.Set<Order>() on e.OrderId equals o.Id
            where o.PaidAt != null
            select new { o.PaidAt, e.CreatedAt }).ToListAsync(ct);
        return [.. shipped.Select(s => s.CreatedAt - s.PaidAt!.Value)];
    }

    private static TimeSpan? Average(List<TimeSpan> times) =>
        times.Count == 0 ? null : TimeSpan.FromTicks((long)times.Average(t => t.Ticks));
}
