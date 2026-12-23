using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

/// <summary>Finds an order by the secret in the buyer's link, and the orders of a buyer who is signed in.</summary>
public sealed class OrderReader(OrakDbContext db, TimeProvider clock)
{
    public const int PageSize = 10;

    private const int ShownLines = 3;

    /// <summary>
    /// The orders the buyer made while signed in, and those made for the buyer's number: they get the messages about them.
    /// </summary>
    /// <param name="buyer">Whose they are.</param>
    /// <param name="page">Counted from 1.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The newest first; null when there is no such page.</returns>
    public async Task<BuyerOrderPage?> ListAsync(SignedInBuyer buyer, int page, CancellationToken ct)
    {
        var orders = db.Set<Order>().AsNoTracking().Where(o => o.BuyerId == buyer.Id || o.Mobile == buyer.Mobile);
        var pageCount = Math.Max(1, (int)Math.Ceiling(await orders.CountAsync(ct) / (double)PageSize));
        if (page < 1 || page > pageCount)
        {
            return null;
        }

        var found = await orders.Include(o => o.Lines)
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .ToListAsync(ct);
        return new BuyerOrderPage(
            [
                .. found.Select(o => new BuyerOrderItem(
                    o.AccessToken,
                    o.ReferenceCode,
                    o.Status,
                    o.CreatedAt,
                    o.TotalRial / ShopProductValidator.RialPerToman,
                    CanBePaid(o),
                    o.TrackingCode,
                    [.. o.Lines.OrderBy(l => l.LineNumber).Take(ShownLines).Select(l => $"{l.ProductName} {l.ColorName}".TrimEnd())],
                    Math.Max(0, o.Lines.Count - ShownLines))),
            ],
            page,
            pageCount);
    }

    public async Task<OrderDetails?> FindAsync(string accessToken, CancellationToken ct)
    {
        if (accessToken.Length != CheckoutService.AccessTokenLength)
        {
            return null;
        }

        return await db.Set<Order>().AsNoTracking().Include(o => o.Lines)
            .SingleOrDefaultAsync(o => o.AccessToken == accessToken, ct) is { } order
            ? await DescribeAsync(order, ct)
            : null;
    }

    /// <param name="order">With its lines.</param>
    /// <param name="ct">Cancels the operation.</param>
    internal async Task<OrderDetails> DescribeAsync(Order order, CancellationToken ct)
    {
        const int rial = ShopProductValidator.RialPerToman;
        var refunds = await db.Set<OrderPayment>()
            .Where(p => p.OrderId == order.Id && p.RequiresRefund)
            .Select(p => p.RefundedAt)
            .ToListAsync(ct);
        var returns = await db.Set<OrderReturn>()
            .Where(r => r.OrderId == order.Id && r.AmountRial > 0)
            .Select(r => new { r.AmountRial, r.RefundedAt })
            .ToListAsync(ct);
        return new OrderDetails(
            order.ReferenceCode,
            order.Status,
            order.CreatedAt,
            order.ReservedUntil,
            CanBePaid(order),
            refunds.Contains(null),
            refunds.Count > 0 && !refunds.Contains(null),
            returns.Sum(r => r.AmountRial) / rial,
            returns.All(r => r.RefundedAt is not null),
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
                    l.ProductName, l.ColorName, l.SaleUnit, l.UnitPriceRial / rial, l.Quantity, l.LineTotalRial / rial)),
            ]);
    }

    private bool CanBePaid(Order order) =>
        order.Status == OrderStatus.PendingPayment && order.ReservedUntil > clock.GetUtcNow();
}
