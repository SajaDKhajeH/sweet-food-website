using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Reports;

/// <summary>
/// What each discount sold and cost (F-SHP-49), of the orders that were paid and not cancelled. What came back later is
/// not taken off. For the tenant owner only (SECURITY.md §3).
/// </summary>
public sealed class DiscountsReportService(OrakDbContext db, IPermissionGuard guard)
{
    public async Task<Result<DiscountsReport>> GetAsync(ReportRange range, CancellationToken ct)
    {
        if (guard.Require(Permission.ViewSalesReports) is { IsSuccess: false } denied)
        {
            return Result.Failure<DiscountsReport>(denied.Error!);
        }

        var (start, end) = (range.Start, range.End);
        var paid = db.Set<Order>().AsNoTracking()
            .Where(o => o.PaidAt >= start && o.PaidAt < end && o.Status != OrderStatus.Cancelled);
        var orders = await paid
            .Where(o => o.CodeDiscountId != null || o.CartDiscountId != null)
            .Select(o => new
            {
                o.Id,
                o.CodeDiscountId,
                o.CartDiscountId,
                GoodsRial = o.ItemsTotalRial - o.DiscountRial,
                o.DiscountRial,
                o.ShippingDiscountRial,
            })
            .ToListAsync(ct);
        var lines = await (
            from line in db.Set<OrderLine>().AsNoTracking()
            join order in paid on line.OrderId equals order.Id
            where line.DiscountId != null
            select new { line.OrderId, Line = line }).ToListAsync(ct);

        var used = new List<(Guid Discount, Guid Order, decimal SalesRial, decimal GivenRial)>();
        foreach (var order in orders)
        {
            if (order.CartDiscountId is { } cart)
            {
                used.Add((cart, order.Id, order.GoodsRial, order.DiscountRial));
            }

            if (order.CodeDiscountId is { } code)
            {
                // Beside a discount of the cart, the code is one for the shipping.
                used.Add((code, order.Id, order.GoodsRial, order.ShippingDiscountRial + (order.CartDiscountId is null ? order.DiscountRial : 0)));
            }
        }

        used.AddRange(lines.Select(l => (l.Line.DiscountId!.Value, l.OrderId, l.Line.NetRial, GivenFor(l.Line))));
        var ids = used.Select(u => u.Discount).Distinct().ToList();
        var discounts = await db.Set<Discount>().AsNoTracking().Where(d => ids.Contains(d.Id))
            .Select(d => new { d.Id, d.Name, d.Kind, d.Code }).ToListAsync(ct);
        return Result.Success(new DiscountsReport(
            range,
            [
                .. discounts.GroupJoin(used, d => d.Id, u => u.Discount, (d, uses) => new DiscountsReportItem(
                        d.Id,
                        d.Name,
                        d.Kind,
                        d.Code,
                        uses.Select(u => u.Order).Distinct().Count(),
                        uses.Sum(u => u.SalesRial) / ShopProductValidator.RialPerToman,
                        uses.Sum(u => u.GivenRial) / ShopProductValidator.RialPerToman))
                    .OrderByDescending(i => i.SalesToman).ThenBy(i => i.Name),
            ],
            await paid.CountAsync(ct),
            used.Select(u => u.Order).Distinct().Count(),
            used.Sum(u => u.GivenRial) / ShopProductValidator.RialPerToman));
    }

    private static decimal GivenFor(OrderLine line)
    {
        const int rial = ShopProductValidator.RialPerToman;
        return (SaleQuantity.TotalToman(line.ListPriceRial / rial, line.Quantity) * rial) - line.LineTotalRial;
    }
}
