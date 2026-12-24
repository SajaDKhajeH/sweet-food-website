using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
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
        var paid = await Read(db.Set<Order>().Where(o => o.PaidAt >= from && o.PaidAt < until)).ToListAsync(ct);
        var entries = paid
            .Select(o => new SaleEntry(
                o.PaidAt!.Value, o, IsReturn: false, o.ItemsTotalRial - o.DiscountRial, o.ShippingPriceRial, [.. o.Lines.Select(Whole)]))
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
                order,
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
            var left = order.TotalRial - earlier[order.Id].Sum(r => r.AmountRial) - order.KeptRial;
            var shipping = Math.Min(order.ShippingPriceRial, left);
            var gone = earlier[order.Id].SelectMany(r => r.Lines).ToLookup(l => l.OrderLineId);
            return new SaleEntry(
                cancelled.At,
                order,
                IsReturn: true,
                left - shipping,
                shipping,
                [
                    .. WithoutKept(order.KeptRial, order.Lines.Select(l => Part(
                        l, l.Quantity - gone[l.Id].Sum(b => b.Quantity), l.NetRial - gone[l.Id].Sum(b => b.AmountRial)))),
                ]);
        });
    }

    /// <summary>What the shop kept is for what it sewed, so that much of its price does not go back (ADR-0026).</summary>
    private static IEnumerable<SaleEntryLine> WithoutKept(decimal keptRial, IEnumerable<SaleEntryLine> lines)
    {
        foreach (var line in lines.OrderBy(l => l.SizeName != SizeNames.MadeToMeasure))
        {
            var kept = Math.Min(keptRial, line.AmountRial);
            keptRial -= kept;
            yield return line with { AmountRial = line.AmountRial - kept };
        }
    }

    private static Task<Dictionary<Guid, SaleOrder>> ReadOrdersAsync(OrakDbContext db, IQueryable<Guid> ids, CancellationToken ct) =>
        Read(db.Set<Order>().Where(o => ids.Contains(o.Id))).ToDictionaryAsync(o => o.Id, ct);

    // Without the address and the texts of an order: a report of a year has tens of thousands of them.
    private static IQueryable<SaleOrder> Read(IQueryable<Order> orders) => orders.AsSplitQuery().Select(o => new SaleOrder(
        o.Id,
        o.ReferenceCode,
        o.Source,
        o.Province,
        o.City,
        o.ShippingMethodName,
        o.PaidAt,
        o.ItemsTotalRial,
        o.DiscountRial,
        o.ShippingPriceRial,
        o.TotalRial,
        o.KeptRial,
        o.Lines.Select(l => new SaleOrderLine(
            l.Id, l.ProductId, l.VariantId, l.ProductName, l.ColorName, l.SizeName, l.SaleUnit, l.Quantity, l.LineTotalRial - l.OrderDiscountRial)).ToList()));

    private static SaleEntryLine Whole(SaleOrderLine line) => Part(line, line.Quantity, line.NetRial);

    private static SaleEntryLine Part(SaleOrderLine line, decimal quantity, decimal amountRial) =>
        new(line.ProductId, line.VariantId, line.ProductName, line.ColorName, line.SizeName, line.SaleUnit, quantity, amountRial);
}
