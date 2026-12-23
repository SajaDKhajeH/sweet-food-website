using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Reports;

/// <summary>
/// How many buyers came as far as an order and did not buy (CR-06). For the tenant owner only (SECURITY.md §3). A cart
/// that never became an order cannot be counted: it is only in the browser of the buyer.
/// </summary>
public sealed class UnfinishedReportService(OrakDbContext db, IPermissionGuard guard)
{
    public async Task<Result<UnfinishedReport>> GetAsync(ReportRange range, CancellationToken ct)
    {
        if (guard.Require(Permission.ViewSalesReports) is { IsSuccess: false } denied)
        {
            return Result.Failure<UnfinishedReport>(denied.Error!);
        }

        var (start, end) = (range.Start, range.End);
        var groups = await db.Set<Order>().AsNoTracking()
            .Where(o => o.CreatedAt >= start && o.CreatedAt < end)
            .GroupBy(o => new { o.Status, WasPaid = o.PaidAt != null, o.CancelReason })
            .Select(g => new { g.Key.Status, g.Key.WasPaid, g.Key.CancelReason, Orders = g.Count(), Rial = g.Sum(o => o.ItemsTotalRial - o.DiscountRial) })
            .ToListAsync(ct);
        return Result.Success(new UnfinishedReport(
            range,
            groups.Sum(g => g.Orders),
            [
                .. groups.GroupBy(g => OutcomeOf(g.Status, g.WasPaid)).OrderBy(g => g.Key)
                    .Select(g => (g.Key, g.Sum(x => x.Orders), Toman(g.Sum(x => x.Rial)))),
            ],
            [
                .. groups.Where(g => g.Status == OrderStatus.Cancelled).GroupBy(g => g.CancelReason)
                    .Select(g => (g.Key, Orders: g.Sum(x => x.Orders), Toman(g.Sum(x => x.Rial))))
                    .OrderByDescending(g => g.Orders).ThenBy(g => g.Key),
            ]));
    }

    private static OrderOutcome OutcomeOf(OrderStatus status, bool wasPaid) => status switch
    {
        OrderStatus.PendingPayment => OrderOutcome.Waiting,
        OrderStatus.Expired => OrderOutcome.Expired,
        OrderStatus.Cancelled => wasPaid ? OrderOutcome.CancelledPaid : OrderOutcome.CancelledUnpaid,
        _ => OrderOutcome.Sold,
    };

    private static decimal Toman(decimal rial) => rial / ShopProductValidator.RialPerToman;
}
