using Microsoft.EntityFrameworkCore;
using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

/// <summary>Finds an order by the secret in the buyer's link, and the orders of a buyer who is signed in.</summary>
public sealed class OrderReader(OrakDbContext db, IMediaReader media, SewingReader sewing, ReviewForm reviews, TimeProvider clock)
{
    public const int PageSize = 10;

    private const int ShownLines = 3;

    private const int ShownImages = 4;

    // The events a buyer is told the time of. The others are for the staff.
    private static readonly Dictionary<OrderEventKind, OrderStatus> Steps = new[]
    {
        OrderStatus.Paid, OrderStatus.Preparing, OrderStatus.Shipped, OrderStatus.Delivered, OrderStatus.Cancelled, OrderStatus.Expired,
    }.ToDictionary(OrderEvent.KindOf);

    /// <summary>
    /// The orders the buyer made while signed in, and those made for the buyer's number: they get the messages about them.
    /// </summary>
    /// <param name="buyer">Whose they are.</param>
    /// <param name="filter">Which of them.</param>
    /// <param name="page">Counted from 1.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The newest first; null when there is no such page.</returns>
    public async Task<BuyerOrderPage?> ListAsync(SignedInBuyer buyer, BuyerOrderFilter filter, int page, CancellationToken ct)
    {
        var all = db.Set<Order>().AsNoTracking().Where(o => o.BuyerId == buyer.Id || o.Mobile == buyer.Mobile);
        var orders = Filtered(all, filter);
        var totalCount = await all.CountAsync(ct);
        var count = filter == BuyerOrderFilter.All ? totalCount : await orders.CountAsync(ct);
        var pageCount = Math.Max(1, (int)Math.Ceiling(count / (double)PageSize));
        if (page < 1 || page > pageCount)
        {
            return null;
        }

        var found = await orders.Include(o => o.Lines)
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .ToListAsync(ct);
        var ids = found.Select(o => o.Id).ToList();
        var times = await TimesAsync(ids, ct);
        var refunds = await RefundsAsync(ids, ct);
        var sewn = await sewing.StatesAsync(found, ct);
        var unreviewed = await reviews.FindUnreviewedAsync(found, ct);
        var products = await ProductsAsync(found.SelectMany(o => o.Lines), ct);
        return new BuyerOrderPage([.. found.Select(ToItem)], filter, page, pageCount, totalCount);

        BuyerOrderItem ToItem(Order order)
        {
            var lines = order.Lines.OrderBy(l => l.LineNumber).ToList();
            return new BuyerOrderItem(
                order.AccessToken,
                order.ReferenceCode,
                StateOf(order, times[order.Id], refunds[order.Id]) with { Sewing = sewn.GetValueOrDefault(order.Id) },
                order.CreatedAt,
                order.TotalRial / ShopProductValidator.RialPerToman,
                order.TrackingCode,
                [.. lines.Take(ShownLines).Select(l => new GoodsName(l.ProductName, l.ColorName, l.SizeName))],
                Math.Max(0, lines.Count - ShownLines),
                [
                    .. lines.Select(l => products.GetValueOrDefault(l.VariantId)?.Image).OfType<MediaImage>()
                        .DistinctBy(i => i.Id).Take(ShownImages),
                ],
                unreviewed.Contains(order.Id));
        }
    }

    /// <param name="accessToken">The secret in the link.</param>
    /// <param name="buyer">Who looks at it, if somebody is signed in.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<BuyerOrder?> FindAsync(string accessToken, SignedInBuyer? buyer, CancellationToken ct)
    {
        if (accessToken.Length != CheckoutService.AccessTokenLength
            || await db.Set<Order>().AsNoTracking().Include(o => o.Lines)
                .SingleOrDefaultAsync(o => o.AccessToken == accessToken, ct) is not { } order)
        {
            return null;
        }

        var times = (await TimesAsync([order.Id], ct))[order.Id];
        var refunds = (await RefundsAsync([order.Id], ct))[order.Id];
        return new BuyerOrder(
            Describe(order),
            StateOf(order, times, refunds) with { Sewing = (await sewing.StatesAsync([order], ct)).GetValueOrDefault(order.Id) },
            buyer is not null && (order.BuyerId == buyer.Id || order.Mobile == buyer.Mobile),
            times.ToDictionary(t => t.Status, t => t.At),
            await ProductsAsync(order.Lines, ct),
            await db.Set<OrderPayment>()
                .Where(p => p.OrderId == order.Id && p.IsRest && p.Status == OrderPaymentStatus.Succeeded && !p.RequiresRefund)
                .SumAsync(p => p.AmountRial, ct) / ShopProductValidator.RialPerToman)
        {
            Sewing = await sewing.ListAsync(order, ct),
            Reviews = await reviews.InviteAsync(order, ct),
        };
    }

    /// <param name="order">With its lines.</param>
    internal OrderDetails Describe(Order order)
    {
        const int rial = ShopProductValidator.RialPerToman;
        return new OrderDetails(
            order.ReferenceCode,
            order.Status,
            order.CreatedAt,
            order.ReservedUntil,
            CanBePaid(order),
            order.TrackingCode,
            order.FullName,
            LogRedaction.MaskMobiles(order.Mobile),
            order.Province,
            order.City,
            order.Address,
            order.PostalCode,
            order.BuyerNote,
            order.ShippingMethodName,
            order.ShippingPriceRial / rial,
            order.IsShippingPaidToCarrier,
            order.ItemsTotalRial / rial,
            order.TotalRial / rial,
            [
                .. order.Lines.OrderBy(l => l.LineNumber).Select(l => new OrderDetailsLine(
                    l.VariantId, l.ProductName, l.ColorName, l.SizeName, l.SaleUnit, l.ListPriceRial / rial, l.UnitPriceRial / rial, l.Quantity, l.LineTotalRial / rial, l.Measures)),
            ])
        {
            DiscountToman = order.DiscountRial / rial,
            DiscountCode = order.DiscountCode,
            CartDiscountName = order.CartDiscountName,
            ShippingDiscountToman = order.ShippingDiscountRial / rial,
            RestToman = order.RestRial / rial,
            OwesRest = order.OwesRest,
            KeptToman = order.KeptRial / rial,
        };
    }

    private IQueryable<Order> Filtered(IQueryable<Order> orders, BuyerOrderFilter filter) => filter switch
    {
        BuyerOrderFilter.Open => orders.Where(o => o.Status == OrderStatus.PendingPayment
            || o.Status == OrderStatus.Paid
            || o.Status == OrderStatus.Preparing
            || o.Status == OrderStatus.Shipped
            || db.Set<OrderPayment>().Any(p => p.OrderId == o.Id && p.RequiresRefund && p.RefundedAt == null)
            || db.Set<OrderReturn>().Any(r => r.OrderId == o.Id && r.AmountRial > r.OffRestRial && r.RefundedAt == null)
            || o.RestRial > 0 && o.Status == OrderStatus.Delivered),
        BuyerOrderFilter.Delivered => orders.Where(o => o.Status == OrderStatus.Delivered),
        BuyerOrderFilter.Ended => orders.Where(o => o.Status == OrderStatus.Cancelled || o.Status == OrderStatus.Expired),
        _ => orders,
    };

    /// <summary>The last time of each step. An order that expired can be paid after all, so there can be several.</summary>
    private async Task<ILookup<Guid, StepTime>> TimesAsync(IReadOnlyCollection<Guid> orders, CancellationToken ct)
    {
        var kinds = Steps.Keys.ToList();
        var found = await db.Set<OrderEvent>()
            .Where(e => orders.Contains(e.OrderId) && kinds.Contains(e.Kind))
            .GroupBy(e => new { e.OrderId, e.Kind })
            .Select(g => new { g.Key.OrderId, g.Key.Kind, At = g.Max(e => e.CreatedAt) })
            .ToListAsync(ct);
        return found.ToLookup(e => e.OrderId, e => new StepTime(Steps[e.Kind], e.At));
    }

    /// <summary>Whole payments of orders that came to nothing, and the money of returns.</summary>
    private async Task<ILookup<Guid, Refund>> RefundsAsync(IReadOnlyCollection<Guid> orders, CancellationToken ct)
    {
        var payments = await db.Set<OrderPayment>()
            .Where(p => orders.Contains(p.OrderId) && p.RequiresRefund)
            .Select(p => new Refund(p.OrderId, p.RefundAmountRial ?? p.AmountRial, p.RefundedAt != null))
            .ToListAsync(ct);
        var returns = await db.Set<OrderReturn>()
            .Where(r => orders.Contains(r.OrderId) && r.AmountRial > r.OffRestRial)
            .Select(r => new Refund(r.OrderId, r.AmountRial - r.OffRestRial, r.RefundedAt != null))
            .ToListAsync(ct);
        return payments.Concat(returns).ToLookup(r => r.OrderId);
    }

    /// <summary>Today's pictures, also of what is not for sale any more: the buyer knows it by them.</summary>
    private async Task<IReadOnlyDictionary<Guid, BoughtProduct>> ProductsAsync(IEnumerable<OrderLine> lines, CancellationToken ct)
    {
        var ids = lines.Select(l => l.VariantId).Distinct().ToList();
        var published = ShopCatalogReader.Published(db);
        var rows = await db.Set<ShopProductVariant>().AsNoTracking()
            .Where(v => ids.Contains(v.Id))
            .Join(
                db.Set<ShopProduct>(),
                v => v.ProductId,
                p => p.Id,
                (v, p) => new
                {
                    v.Id,
                    Slug = v.IsActive && published.Any(x => x.Id == p.Id) ? p.Slug : null,
                    ImageId = v.ImageMediaId
                        ?? p.Images.Where(i => i.IsCover).Select(i => (Guid?)i.MediaAssetId).FirstOrDefault(),
                })
            .ToListAsync(ct);
        var images = await media.FindAsync([.. rows.Select(r => r.ImageId).OfType<Guid>().Distinct()], ct);
        return rows.ToDictionary(
            r => r.Id, r => new BoughtProduct(r.Slug, r.ImageId is { } image ? images.GetValueOrDefault(image) : null));
    }

    private BuyerOrderState StateOf(Order order, IEnumerable<StepTime> times, IEnumerable<Refund> refunds) => new(
        order.Status,
        times.Where(t => t.Status == order.Status).Select(t => (DateTimeOffset?)t.At).FirstOrDefault(),
        order.ReservedUntil,
        CanBePaid(order),
        refunds.Where(r => !r.IsDone).Sum(r => r.AmountRial) / ShopProductValidator.RialPerToman,
        refunds.Where(r => r.IsDone).Sum(r => r.AmountRial) / ShopProductValidator.RialPerToman,
        IsSent: order.Source != OrderSource.InStore,
        order.OwesRest ? order.RestRial / ShopProductValidator.RialPerToman : 0,
        order.KeptRial / ShopProductValidator.RialPerToman);

    private bool CanBePaid(Order order) =>
        order.Status == OrderStatus.PendingPayment && order.ReservedUntil > clock.GetUtcNow();

    private sealed record StepTime(OrderStatus Status, DateTimeOffset At);

    private sealed record Refund(Guid OrderId, decimal AmountRial, bool IsDone);
}
