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

        const int rial = ShopProductValidator.RialPerToman;
        if (await db.Set<Order>().AsNoTracking().Include(o => o.Lines)
            .SingleOrDefaultAsync(o => o.AccessToken == accessToken, ct) is not { } order)
        {
            return null;
        }

        return new OrderDetails(
            order.ReferenceCode,
            order.Status,
            order.CreatedAt,
            order.ReservedUntil,
            order.Status == OrderStatus.PendingPayment && order.ReservedUntil > clock.GetUtcNow(),
            await db.Set<OrderPayment>().AnyAsync(p => p.OrderId == order.Id && p.RequiresRefund, ct),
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
