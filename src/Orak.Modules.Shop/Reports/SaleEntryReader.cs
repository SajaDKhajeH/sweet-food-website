using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Reports;

/// <summary>
/// The one place that knows what a sale is (SHOP.md §11), so that two reports never show two numbers for the same thing.
/// </summary>
internal static class SaleEntryReader
{
    /// <returns>Every sale and every return between the two moments, the second one not included.</returns>
    public static async Task<IReadOnlyList<SaleEntry>> ReadAsync(
        OrakDbContext db, DateTimeOffset from, DateTimeOffset until, CancellationToken ct)
    {
        var paid = await db.Set<Order>().AsNoTracking().AsSplitQuery().Include(o => o.Lines)
            .Where(o => o.PaidAt >= from && o.PaidAt < until)
            .ToListAsync(ct);
        var entries = paid
            .Select(o => new SaleEntry(
                o.PaidAt!.Value, o.Id, o.Source, IsReturn: false, o.ItemsTotalRial, o.ShippingPriceRial, [.. o.Lines.Select(Whole)]))
            .ToList();

        var returns = await db.Set<OrderReturn>().AsNoTracking().AsSplitQuery().Include(r => r.Lines)
            .Where(r => r.CreatedAt >= from && r.CreatedAt < until)
            .ToListAsync(ct);
        var returnedFrom = await ReadOrdersAsync(db, db.Set<OrderReturn>()
            .Where(r => r.CreatedAt >= from && r.CreatedAt < until).Select(r => r.OrderId), ct);
        foreach (var back in returns)
        {
            var order = returnedFrom[back.OrderId];
            entries.Add(new SaleEntry(
                back.CreatedAt,
                order.Id,
                order.Source,
                IsReturn: true,
                back.AmountRial,
                ShippingRial: 0,
                [.. back.Lines.Select(b => Part(order.Lines.Single(l => l.Id == b.OrderLineId), b.Quantity, b.AmountRial))]));
        }

        entries.AddRange(await ReadCancelledAsync(db, from, until, ct));
        return entries;
    }

    /// <summary>What an earlier return left of an order goes back when it is cancelled.</summary>
    private static async Task<IEnumerable<SaleEntry>> ReadCancelledAsync(
        OrakDbContext db, DateTimeOffset from, DateTimeOffset until, CancellationToken ct)
    {
        var events = db.Set<OrderEvent>().Where(e => e.Kind == OrderEventKind.Cancelled && e.CreatedAt >= from && e.CreatedAt < until);
        var times = await events
            .Where(e => db.Set<Order>().Any(o => o.Id == e.OrderId && o.PaidAt != null && o.Status == OrderStatus.Cancelled))
            .GroupBy(e => e.OrderId)
            .Select(g => new { OrderId = g.Key, At = g.Min(e => e.CreatedAt) })
            .ToListAsync(ct);
        var orders = await ReadOrdersAsync(db, events.Select(e => e.OrderId), ct);
        var earlier = (await db.Set<OrderReturn>().AsNoTracking().AsSplitQuery().Include(r => r.Lines)
            .Where(r => events.Any(e => e.OrderId == r.OrderId))
            .ToListAsync(ct)).ToLookup(r => r.OrderId);

        return times.Select(cancelled =>
        {
            var order = orders[cancelled.OrderId];
            var left = order.TotalRial - earlier[order.Id].Sum(r => r.AmountRial);
            var shipping = Math.Min(order.ShippingPriceRial, left);
            var gone = earlier[order.Id].SelectMany(r => r.Lines).ToLookup(l => l.OrderLineId);
            return new SaleEntry(
                cancelled.At,
                order.Id,
                order.Source,
                IsReturn: true,
                left - shipping,
                shipping,
                [
                    .. order.Lines.Select(l => Part(
                        l, l.Quantity - gone[l.Id].Sum(b => b.Quantity), l.LineTotalRial - gone[l.Id].Sum(b => b.AmountRial))),
                ]);
        });
    }

    private static async Task<Dictionary<Guid, Order>> ReadOrdersAsync(OrakDbContext db, IQueryable<Guid> ids, CancellationToken ct) =>
        await db.Set<Order>().AsNoTracking().AsSplitQuery().Include(o => o.Lines)
            .Where(o => ids.Contains(o.Id))
            .ToDictionaryAsync(o => o.Id, ct);

    private static SaleEntryLine Whole(OrderLine line) => Part(line, line.Quantity, line.LineTotalRial);

    private static SaleEntryLine Part(OrderLine line, decimal quantity, decimal amountRial) =>
        new(line.ProductId, line.VariantId, line.ProductName, line.ColorName, line.SaleUnit, quantity, amountRial);
}
