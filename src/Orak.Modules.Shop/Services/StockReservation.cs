using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Caching;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// Moves stock between the variants and an order, by adding to the stored value. Both need a transaction and go through
/// the variants in the same sequence, so that two orders cannot block each other. The caller saves
/// the context afterwards, which tells the public site.
/// </summary>
internal static class StockReservation
{
    /// <summary>
    /// Locks the variants before a change of their product, in the sequence the orders take them, until the commit.
    /// </summary>
    public static async Task LockAsync(OrakDbContext db, IEnumerable<Guid> variantIds, CancellationToken ct)
    {
        foreach (var id in variantIds.Order())
        {
            await db.Set<ShopProductVariant>()
                .Where(v => v.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.StockQuantity, v => v.StockQuantity), ct);
        }
    }

    /// <returns>False when some of it is gone; the caller rolls back what was taken.</returns>
    public static async Task<bool> TakeAsync(
        OrakDbContext db, ICacheInvalidationPublisher cache, IEnumerable<OrderLine> lines, CancellationToken ct)
    {
        foreach (var line in lines.OrderBy(l => l.VariantId))
        {
            var taken = await db.Set<ShopProductVariant>()
                .Where(v => v.Id == line.VariantId && v.IsActive && v.StockQuantity >= line.Quantity)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.StockQuantity, v => v.StockQuantity - line.Quantity), ct);
            if (taken == 0)
            {
                return false;
            }
        }

        cache.Publish(CacheTags.Pages);
        return true;
    }

    public static Task ReturnAsync(
        OrakDbContext db, ICacheInvalidationPublisher cache, IEnumerable<OrderLine> lines, CancellationToken ct) =>
        ReturnAsync(db, cache, lines.Select(l => (l.VariantId, l.Quantity)), ct);

    public static async Task ReturnAsync(
        OrakDbContext db,
        ICacheInvalidationPublisher cache,
        IEnumerable<(Guid VariantId, decimal Quantity)> parts,
        CancellationToken ct)
    {
        foreach (var (variantId, quantity) in parts.OrderBy(p => p.VariantId))
        {
            await db.Set<ShopProductVariant>()
                .Where(v => v.Id == variantId)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.StockQuantity, v => v.StockQuantity + quantity), ct);
        }

        cache.Publish(CacheTags.Pages);
    }
}
