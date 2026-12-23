using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Reports;

/// <summary>
/// The one place that knows what a purchase of a buyer is (SHOP.md §11). A buyer is a mobile number, whether they were
/// signed in or not; who bought over the counter without giving one is nobody.
/// </summary>
internal static class PurchaseReader
{
    public static IQueryable<Purchase> All(OrakDbContext db) =>
        from o in db.Set<Order>().AsNoTracking()
        join r in db.Set<OrderReturn>().GroupBy(r => r.OrderId).Select(g => new { OrderId = g.Key, Rial = g.Sum(r => r.AmountRial) })
            on o.Id equals r.OrderId into returns
        from r in returns.DefaultIfEmpty()
        where o.PaidAt != null && o.Status != OrderStatus.Cancelled && o.Mobile != string.Empty
        select new Purchase
        {
            OrderId = o.Id,
            Mobile = o.Mobile,
            PaidAt = o.PaidAt!.Value,
            NetRial = o.ItemsTotalRial - o.DiscountRial - ((decimal?)r.Rial ?? 0),
        };

    /// <summary>Of each number, the order it bought last: its name is the one to show.</summary>
    public static async Task<IReadOnlyDictionary<string, (Guid OrderId, string Name, string City)>> FindLatestAsync(
        OrakDbContext db, IReadOnlyCollection<string> mobiles, CancellationToken ct) =>
        (await db.Set<Order>().AsNoTracking()
            .Where(o => mobiles.Contains(o.Mobile) && o.PaidAt != null && o.Status != OrderStatus.Cancelled)
            .GroupBy(o => o.Mobile)
            .Select(g => g.OrderByDescending(o => o.PaidAt).ThenBy(o => o.Id)
                .Select(o => new { o.Mobile, o.Id, o.FullName, o.City }).First())
            .ToListAsync(ct))
        .ToDictionary(o => o.Mobile, o => (o.Id, o.FullName, o.City));
}
