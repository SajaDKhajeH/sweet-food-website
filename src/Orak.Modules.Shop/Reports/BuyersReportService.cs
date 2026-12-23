using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Reports;

/// <summary>Whether buyers come back, and who they are (CR-08). For the tenant owner only (SECURITY.md §3).</summary>
public sealed class BuyersReportService(OrakDbContext db, IPermissionGuard guard, TimeProvider clock)
{
    private const int TopCount = 20;

    public async Task<Result<BuyersReport>> GetAsync(ReportRange range, CancellationToken ct)
    {
        if (guard.Require(Permission.ViewBuyers) is { IsSuccess: false } denied)
        {
            return Result.Failure<BuyersReport>(denied.Error!);
        }

        var (start, end) = (range.Start, range.End);
        var buyers = await PurchaseReader.All(db)
            .Where(p => p.PaidAt < end)
            .GroupBy(p => p.Mobile)
            .Select(g => new
            {
                Mobile = g.Key,
                First = g.Min(p => p.PaidAt),
                Last = g.Max(p => p.PaidAt),
                Orders = g.Sum(p => p.PaidAt >= start ? 1 : 0),
                Rial = g.Sum(p => p.PaidAt >= start ? p.NetRial : 0),
            })
            .Where(b => b.Orders > 0)
            .ToListAsync(ct);
        var top = buyers.OrderByDescending(b => b.Rial).ThenByDescending(b => b.Orders).ThenBy(b => b.Mobile).Take(TopCount).ToList();
        var latest = await PurchaseReader.FindLatestAsync(db, [.. top.Select(b => b.Mobile)], ct);
        var quietSince = clock.GetUtcNow().AddDays(-BuyerFileService.QuietAfterDays);
        return Result.Success(new BuyersReport(
            range,
            buyers.Count(b => b.First >= start),
            Toman(buyers.Where(b => b.First >= start).Sum(b => b.Rial)),
            buyers.Count(b => b.First < start),
            Toman(buyers.Where(b => b.First < start).Sum(b => b.Rial)),
            [
                .. top.Select(b => new BuyerItem(
                    latest[b.Mobile].OrderId,
                    latest[b.Mobile].Name,
                    latest[b.Mobile].City,
                    b.Mobile,
                    b.Orders,
                    Toman(b.Rial),
                    b.Last)),
            ],
            await db.Set<Order>().CountAsync(
                o => o.PaidAt >= start && o.PaidAt < end && o.Status != OrderStatus.Cancelled && o.Mobile == string.Empty, ct),
            await PurchaseReader.All(db).GroupBy(p => p.Mobile).CountAsync(g => g.Max(p => p.PaidAt) < quietSince, ct)));
    }

    private static decimal Toman(decimal rial) => rial / ShopProductValidator.RialPerToman;
}
