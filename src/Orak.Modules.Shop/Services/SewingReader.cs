using Microsoft.EntityFrameworkCore;
using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Services;

/// <summary>What the buyers are told about the sewing of their garments (SHOP.md §12.5).</summary>
public sealed class SewingReader(OrakDbContext db, IPrivateImages images)
{
    // Not before: then there is nothing to tell. A cancelled order tells only what becomes of the money.
    private static readonly OrderStatus[] Told = [OrderStatus.Preparing, OrderStatus.Shipped, OrderStatus.Delivered];

    /// <summary>
    /// A photo of the order with this secret, and of no other one. Asked on every request: one that was taken away is gone
    /// at once. The caller disposes the content.
    /// </summary>
    public async Task<MediaFile?> OpenPhotoAsync(
        string accessToken, Guid photo, string variant, bool acceptsWebp, CancellationToken ct) =>
        accessToken.Length == CheckoutService.AccessTokenLength
        && await db.Set<SewingPhoto>().AnyAsync(
            p => p.MediaAssetId == photo
                && db.Set<SewingStep>().Any(s => s.Id == p.SewingStepId
                    && Garments(db).Any(l => l.Id == s.OrderLineId
                        && db.Set<Order>().Any(
                            o => o.Id == l.OrderId && o.AccessToken == accessToken && Told.Contains(o.Status)))),
            ct)
            ? await images.OpenAsync(photo, variant, acceptsWebp, ct)
            : null;

    /// <summary>The lines that are sewn to measure, without those that were given back as a whole.</summary>
    internal static IQueryable<OrderLine> Garments(OrakDbContext db) => db.Set<OrderLine>().AsNoTracking()
        .Where(l => l.SizeName == SizeNames.MadeToMeasure
            && (db.Set<OrderReturnLine>().Where(b => b.OrderLineId == l.Id).Sum(b => (decimal?)b.Quantity) ?? 0) < l.Quantity);

    /// <param name="order">With its lines.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>Those with a step, in the sequence of the order.</returns>
    internal async Task<IReadOnlyList<BuyerSewing>> ListAsync(Order order, CancellationToken ct)
    {
        if (!Told.Contains(order.Status) || !HasGarments(order))
        {
            return [];
        }

        var steps = (await db.Set<SewingStep>().AsNoTracking()
                .Where(s => Garments(db).Any(l => l.Id == s.OrderLineId && l.OrderId == order.Id))
                .OrderByDescending(s => s.Stage)
                .Select(s => new
                {
                    s.OrderLineId,
                    Step = new BuyerSewingStep(
                        s.Stage, s.CreatedAt, s.Note, s.Photos.OrderBy(p => p.SortOrder).Select(p => p.MediaAssetId).ToList()),
                })
                .ToListAsync(ct))
            .ToLookup(s => s.OrderLineId, s => s.Step);
        return
        [
            .. order.Lines.Where(l => steps.Contains(l.Id)).OrderBy(l => l.LineNumber)
                .Select(l => new BuyerSewing(l.ProductName, l.ColorName, [.. steps[l.Id]])),
        ];
    }

    /// <param name="orders">With their lines.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>By order: those that are being prepared, and where a step was recorded.</returns>
    internal async Task<IReadOnlyDictionary<Guid, BuyerSewingState>> StatesAsync(IEnumerable<Order> orders, CancellationToken ct)
    {
        var ids = orders.Where(o => o.Status == OrderStatus.Preparing && HasGarments(o)).Select(o => o.Id).ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, BuyerSewingState>();
        }

        var garments = await Garments(db)
            .Where(l => ids.Contains(l.OrderId))
            .Select(l => new
            {
                l.OrderId,
                Stage = db.Set<SewingStep>().Where(s => s.OrderLineId == l.Id).Max(s => (SewingStage?)s.Stage),
            })
            .ToListAsync(ct);
        return garments.GroupBy(g => g.OrderId, g => g.Stage)
            .Where(o => o.Any(stage => stage is not null))
            .ToDictionary(o => o.Key, o => new BuyerSewingState(o.Distinct().Count() == 1 ? o.First() : null));
    }

    private static bool HasGarments(Order order) => order.Lines.Any(l => l.SizeName == SizeNames.MadeToMeasure);
}
