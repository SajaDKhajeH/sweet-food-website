using Microsoft.EntityFrameworkCore;
using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Caching;

namespace Orak.Modules.Shop.Services;

/// <summary>Reads prices, stock and names for a cart; nothing in the cart itself is trusted.</summary>
public sealed class ShopCartReader(OrakDbContext db, IMediaReader media, DiscountReader discounts, ITenantCache cache)
{
    private bool? _isOrderingEnabled;
    private IReadOnlyList<string>? _shippingNames;

    /// <summary>Whether the shop takes orders on the site; otherwise it is a catalogue (SHOP.md §3).</summary>
    public async Task<bool> IsOrderingEnabledAsync(CancellationToken ct) =>
        _isOrderingEnabled ??= await OnlineOrdering.IsEnabledAsync(db, ct);

    /// <returns>The ways to send an order whose price is known before, in the order of the checkout.</returns>
    public async Task<IReadOnlyList<CheckoutShipping>> ListPricedShippingAsync(CancellationToken ct) =>
        await db.Set<ShippingMethod>()
            .Where(m => m.IsActive && !m.IsPaidToCarrier)
            .OrderBy(m => m.SortOrder).ThenBy(m => m.Id)
            .Select(m => new CheckoutShipping(
                m.Id,
                m.Name,
                m.Description,
                m.PriceRial / ShopProductValidator.RialPerToman,
                m.IsPaidToCarrier,
                m.FreeFromRial / ShopProductValidator.RialPerToman))
            .ToListAsync(ct);

    /// <returns>The names of the ways to send an order, in the order of the checkout; none while the shop takes no orders.</returns>
    public async Task<IReadOnlyList<string>> ListShippingNamesAsync(CancellationToken ct) =>
        _shippingNames ??= await IsOrderingEnabledAsync(ct)
            ? await cache.GetOrReadAsync(
                "shipping-names",
                token => db.Set<ShippingMethod>().Where(m => m.IsActive)
                    .OrderBy(m => m.SortOrder).ThenBy(m => m.Id).Select(m => m.Name).ToListAsync(token),
                ct)
            : [];

    /// <returns>
    /// The lines that are for sale, in the order of the cart. A variant that is unknown, inactive or not published is
    /// left out.
    /// </returns>
    public async Task<IReadOnlyList<ShopCartLine>> ListAsync(ShopCart cart, CancellationToken ct)
    {
        if (cart.Entries.Count == 0)
        {
            return [];
        }

        var ids = cart.Entries.Select(e => e.VariantId).ToList();
        var rows = await db.Set<ShopProductVariant>().AsNoTracking()
            .Where(v => ids.Contains(v.Id) && v.IsActive)
            .Join(
                ShopCatalogReader.Published(db),
                v => v.ProductId,
                p => p.Id,
                (v, p) => new
                {
                    v.Id,
                    v.ProductId,
                    v.ColorName,
                    v.SizeName,
                    v.StockQuantity,
                    p.CategoryId,
                    p.Name,
                    p.Slug,
                    p.SaleUnit,
                    p.UnitPriceRial,
                    p.MinQuantity,
                    p.QuantityStep,
                    p.AskedMeasures,
                    p.PreparationDays,
                    p.SewingExtraRial,
                    ImageId = v.ImageMediaId
                        ?? p.Images.Where(i => i.IsCover).Select(i => (Guid?)i.MediaAssetId).FirstOrDefault(),
                })
            .ToDictionaryAsync(r => r.Id, ct);
        var live = await discounts.LiveAsync(ct);
        var images = await media.FindAsync([.. rows.Values.Select(r => r.ImageId).OfType<Guid>().Distinct()], ct);

        return
        [
            .. from entry in cart.Entries
               let row = rows.GetValueOrDefault(entry.VariantId)
               where row is not null
               let isMadeToMeasure = row.SizeName == SizeNames.MadeToMeasure
               select new ShopCartLine(
                   row.ProductId,
                   row.Id,
                   row.CategoryId,
                   row.Name,
                   row.Slug,
                   row.ColorName,
                   row.SizeName,
                   row.ImageId is { } image ? images.GetValueOrDefault(image) : null,
                   row.SaleUnit,
                   DiscountMath.PriceOf(
                       Deposit.ListPriceRial(row.UnitPriceRial, row.SewingExtraRial, row.SizeName) / ShopProductValidator.RialPerToman, row.ProductId, row.CategoryId, row.SaleUnit, live),
                   row.MinQuantity,
                   row.QuantityStep,
                   SaleQuantity.Available(row.StockQuantity, row.MinQuantity, row.QuantityStep),
                   entry.Quantity,
                   isMadeToMeasure ? MeasureValues.In(row.AskedMeasures) : [],
                   isMadeToMeasure ? row.PreparationDays : null),
        ];
    }
}
