using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

/// <summary>Finds an order by the secret in the buyer's link.</summary>
public sealed class OrderReader(OrakDbContext db, TimeProvider clock)
{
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
        return new OrderDetails(
            order.ReferenceCode,
            order.Status,
            order.CreatedAt,
            order.ReservedUntil,
            order.Status == OrderStatus.PendingPayment && order.ReservedUntil > clock.GetUtcNow(),
            refunds.Contains(null),
            refunds.Count > 0 && !refunds.Contains(null),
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
}
