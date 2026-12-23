using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Reports;

/// <summary>Who buys (F-SHP-35), read from the orders. For the tenant owner only: these are personal data (SECURITY.md §3).</summary>
public sealed class BuyerFileService(OrakDbContext db, IPermissionGuard guard, OrderService orders, TimeProvider clock)
{
    public const int PageSize = 25;

    /// <summary>Somebody who has not bought for so long may not come back by themselves.</summary>
    public const int QuietAfterDays = 90;

    /// <param name="filter">What to show.</param>
    /// <param name="page">Counted from 1.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>Everybody who bought something.</returns>
    public async Task<Result<BuyerPage>> ListAsync(BuyerFilter filter, int page, CancellationToken ct)
    {
        if (guard.Require(Permission.ViewBuyers) is { IsSuccess: false } denied)
        {
            return Result.Failure<BuyerPage>(denied.Error!);
        }

        var purchases = PurchaseReader.All(db);
        var search = PersianText.Normalize(filter.Search);
        if (MobileNumber.TryNormalize(search, out var mobile))
        {
            purchases = purchases.Where(p => p.Mobile == mobile);
        }
        else if (search.Length > 0)
        {
            purchases = purchases.Where(p => db.Set<Order>().Any(o => o.Mobile == p.Mobile && o.FullName.Contains(search)));
        }

        var buyers = purchases.GroupBy(p => p.Mobile)
            .Select(g => new { Mobile = g.Key, Orders = g.Count(), Rial = g.Sum(p => p.NetRial), Last = g.Max(p => p.PaidAt) });
        if (filter.OnlyQuiet)
        {
            var limit = clock.GetUtcNow().AddDays(-QuietAfterDays);
            buyers = buyers.Where(b => b.Last < limit);
        }

        var total = await buyers.CountAsync(ct);
        var skip = (Math.Max(page, 1) - 1L) * PageSize;
        if (skip >= total)
        {
            return Result.Success(new BuyerPage([], total));
        }

        var sorted = filter.Sort switch
        {
            BuyerSort.Amount => buyers.OrderByDescending(b => b.Rial),
            BuyerSort.Orders => buyers.OrderByDescending(b => b.Orders).ThenByDescending(b => b.Rial),
            _ => buyers.OrderByDescending(b => b.Last),
        };
        var rows = await sorted.ThenBy(b => b.Mobile).Skip((int)skip).Take(PageSize).ToListAsync(ct);
        var latest = await PurchaseReader.FindLatestAsync(db, [.. rows.Select(r => r.Mobile)], ct);
        return Result.Success(new BuyerPage(
            [
                .. rows.Select(r => new BuyerItem(
                    latest[r.Mobile].OrderId,
                    latest[r.Mobile].Name,
                    latest[r.Mobile].City,
                    r.Mobile,
                    r.Orders,
                    r.Rial / ShopProductValidator.RialPerToman,
                    r.Last)),
            ],
            total));
    }

    /// <param name="orderId">Any order of the buyer.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result<BuyerFile>> GetAsync(Guid orderId, CancellationToken ct)
    {
        if (guard.Require(Permission.ViewBuyers) is { IsSuccess: false } denied)
        {
            return Result.Failure<BuyerFile>(denied.Error!);
        }

        if (await db.Set<Order>().Where(o => o.Id == orderId && o.Mobile != string.Empty)
            .Select(o => new { o.Mobile, o.FullName }).SingleOrDefaultAsync(ct) is not { } order)
        {
            return Result.Failure<BuyerFile>(ShopErrors.OrderNotFound);
        }

        var mobile = order.Mobile;
        var sums = await PurchaseReader.All(db).Where(p => p.Mobile == mobile).GroupBy(p => p.Mobile)
            .Select(g => new { Orders = g.Count(), Rial = g.Sum(p => p.NetRial), First = g.Min(p => p.PaidAt), Last = g.Max(p => p.PaidAt) })
            .SingleOrDefaultAsync(ct);
        var listed = await orders.ListAsync(new OrderFilter(mobile), 1, ct);
        if (!listed.IsSuccess)
        {
            return Result.Failure<BuyerFile>(listed.Error!);
        }

        var latest = await PurchaseReader.FindLatestAsync(db, [mobile], ct);
        return Result.Success(new BuyerFile(
            latest.TryGetValue(mobile, out var last) ? last.Name : order.FullName,
            mobile,
            sums?.Orders ?? 0,
            (sums?.Rial ?? 0) / ShopProductValidator.RialPerToman,
            sums?.First,
            sums?.Last,
            listed.Value.Items,
            listed.Value.TotalCount));
    }
}
