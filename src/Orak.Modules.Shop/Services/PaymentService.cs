using System.Data.Common;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// Sends the buyer to the gateway and finds out what came of it (SHOP.md §4). Only the answer of the gateway to our own
/// question pays an order, and asking again changes nothing.
/// </summary>
public sealed class PaymentService(
    OrakDbContext db,
    PaymentGateways gateways,
    IDataProtectionProvider protection,
    ITenantContext tenantContext,
    IAuditService audit,
    ICacheInvalidationPublisher cache,
    OrderMessages messages,
    TimeProvider clock,
    ILogger<PaymentService> logger)
{
    /// <summary>What a buyer can choose from now, the card first.</summary>
    public async Task<IReadOnlyList<OnlinePaymentMethod>> ListMethodsAsync(CancellationToken ct)
    {
        var settings = await db.Set<ShopSettings>().AsNoTracking().SingleOrDefaultAsync(ct);
        return settings is null ? [] : [.. gateways.All.Select(g => g.Method).Where(settings.Offers).Order()];
    }

    /// <param name="accessToken">Of the order.</param>
    /// <param name="method">What the buyer chose; one the shop does not offer starts nothing.</param>
    /// <param name="returnUrl">Where the gateway sends the buyer afterwards.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>Where to pay; null when the order cannot be paid (any more) or the gateway does not answer.</returns>
    public async Task<Uri?> StartAsync(string accessToken, OnlinePaymentMethod method, Uri returnUrl, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var found = await db.Set<Order>().AsNoTracking().SingleOrDefaultAsync(o => o.AccessToken == accessToken, ct);
        var isRest = found is { OwesRest: true };
        var order = isRest || (found is { Status: OrderStatus.PendingPayment } && found.ReservedUntil > now) ? found : null;
        if (order is null
            || gateways.For(method) is not { } gateway
            || !(await ListMethodsAsync(ct)).Contains(method)
            || await ReadCredentialsAsync(method, ct) is not { } credentials)
        {
            return null;
        }

        var amount = isRest ? order.RestRial : order.FirstPaymentRial;
        var purchase = gateway.NeedsPurchase ? await DescribeAsync(order, ct) : null;
        if (gateway.NeedsPurchase && purchase is null)
        {
            return null;
        }

        var start = await gateway.StartAsync(new PaymentRequest(credentials, amount, order.ReferenceCode, returnUrl, purchase), ct);
        if (start is null)
        {
            logger.LogWarning("Gateway {Gateway} did not start a payment for order {OrderId}", gateway.Name, order.Id);
            return null;
        }

        // Before the buyer goes there: a payment that is not stored could not be found again.
        db.Add(new OrderPayment(order.Id, gateway.Name, start.Reference, amount, PaymentSchedule.First(now), isRest, start.Token));
        await db.SaveChangesAsync(ct);
        return start.PaymentPage;
    }

    /// <param name="reference">From the return address, which anybody can write.</param>
    /// <param name="field">Any other value of the return, which anybody can write too.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>Null when this shop has no such payment.</returns>
    public async Task<PaymentReturn?> CompleteAsync(string? reference, Func<string, string?> field, CancellationToken ct)
    {
        var found = await db.Set<OrderPayment>().AsNoTracking()
            .Where(p => p.GatewayReference == reference)
            .Join(db.Set<Order>(), p => p.OrderId, o => o.Id, (payment, order) => new { payment, order.AccessToken })
            .SingleOrDefaultAsync(ct);
        if (found is null)
        {
            return null;
        }

        var payment = found.payment;
        if (payment.Status == OrderPaymentStatus.Failed)
        {
            // Before the question: should we stop between the yes of the gateway and our commit, the reconciliation asks again.
            var soon = PaymentSchedule.First(clock.GetUtcNow());
            await db.Set<OrderPayment>()
                .Where(p => p.Id == payment.Id && p.Status == OrderPaymentStatus.Failed)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.NextCheckAt, soon), ct);
        }

        try
        {
            // Kept before the question as well: without it the reconciliation could not ask again. A later one counts, for a
            // buyer who failed at first; one that is made up only spoils the payment of whoever writes it.
            if (payment.Status != OrderPaymentStatus.Succeeded
                && gateways.Named(payment.Gateway)?.ReadReturn(payment.GatewayReference, field) is { Length: <= IPaymentGateway.MaxReturnDataLength } data
                && data != payment.GatewayReturn)
            {
                await db.Set<OrderPayment>()
                    .Where(p => p.Id == payment.Id && p.Status != OrderPaymentStatus.Succeeded)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.GatewayReturn, data), ct);
                payment.Return(data);
            }

            return new PaymentReturn(found.AccessToken, await SettleAsync(payment, ct));
        }
        catch (Exception e) when (e is DbException or DbUpdateException)
        {
            // The buyer may have paid, so no error page: the reconciliation finishes it.
            logger.LogError(e, "Payment {PaymentId} could not be stored after the buyer came back", payment.Id);
            db.ChangeTracker.Clear();
            return new PaymentReturn(found.AccessToken, PaymentOutcome.Unknown);
        }
    }

    /// <summary>Asks the gateway about a payment and, when it was made, pays the order with it.</summary>
    internal async Task<PaymentOutcome> SettleAsync(OrderPayment payment, CancellationToken ct)
    {
        if (payment.Status == OrderPaymentStatus.Succeeded)
        {
            return PaymentOutcome.Succeeded;
        }

        if (gateways.Named(payment.Gateway) is not { } gateway || await ReadCredentialsAsync(gateway.Method, ct) is not { } credentials)
        {
            // Nobody can be asked about it now.
            logger.LogError("Payment {PaymentId} of gateway {Gateway} cannot be verified", payment.Id, payment.Gateway);
            return PaymentOutcome.Unknown;
        }

        var verification = await gateway.VerifyAsync(
            new PaymentQuestion(credentials, payment.GatewayReference, payment.AmountRial, payment.GatewayToken, payment.GatewayReturn), ct);
        if (verification.Outcome == PaymentOutcome.Succeeded)
        {
            await AcceptAsync(payment, verification.BankReference, ct);
        }

        return verification.Outcome;
    }

    private async Task AcceptAsync(OrderPayment payment, string? bankReference, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // First the order, then the payment, as a cancellation does: two that lock the other way round block each other.
        await OrderPlacement.LockAsync(db, payment.OrderId, ct);

        // The first of several answers at once gets here, the others wait above and then find it done.
        var payments = db.Set<OrderPayment>().Where(p => p.Id == payment.Id);
        var accepted = await payments.Where(p => p.Status != OrderPaymentStatus.Succeeded).ExecuteUpdateAsync(
            s => s.SetProperty(p => p.Status, OrderPaymentStatus.Succeeded)
                .SetProperty(p => p.VerifiedAt, now)
                .SetProperty(p => p.NextCheckAt, (DateTimeOffset?)null)
                .SetProperty(p => p.BankReference, bankReference)
                .SetProperty(p => p.RequiresRefund, true),
            ct);
        if (accepted == 0)
        {
            return;
        }

        var code = await OrderCode.ForAuditAsync(db, payment.OrderId, ct);
        if (payment.IsRest && await PayRestAsync(payment.OrderId, payment.AmountRial, ct))
        {
            await payments.ExecuteUpdateAsync(s => s.SetProperty(p => p.RequiresRefund, false), ct);
            db.Add(new OrderEvent(payment.OrderId, OrderEventKind.RestPaid));
            audit.Record(new AuditEntry("Order.RestPaid", nameof(Order), payment.OrderId, code));
            await messages.AddRestPaidAsync(payment.OrderId, payment.AmountRial, ct);
            if (gateways.Named(payment.Gateway)?.WantsDeliveryReport(payment.GatewayReturn) == true)
            {
                // The goods may have arrived before their rest was paid.
                await payments.Where(p => db.Set<Order>().Any(o => o.Id == p.OrderId && o.Status == OrderStatus.Delivered))
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.DeliveryReportAt, now), ct);
            }
        }
        else if (!payment.IsRest && await PayAsync(payment.OrderId, now, ct))
        {
            await payments.ExecuteUpdateAsync(s => s.SetProperty(p => p.RequiresRefund, false), ct);
            db.Add(new OrderEvent(payment.OrderId, OrderEventKind.Paid));
            audit.Record(new AuditEntry("Order.Paid", nameof(Order), payment.OrderId, code));
            await messages.AddPaidAsync(payment.OrderId, notifiesOwner: true, ct);
        }
        else
        {
            logger.LogWarning("Payment {PaymentId} has to be refunded: its order cannot be paid any more", payment.Id);
            audit.Record(new AuditEntry("OrderPayment.RefundDue", nameof(OrderPayment), payment.Id, code));
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    /// <summary>Pays an order of the staff with money that did not come through the gateway (ADR-0020).</summary>
    /// <returns>False when it is an order of the site or cannot be paid (any more).</returns>
    internal async Task<bool> TryPayByHandAsync(Guid orderId, ManualPaymentMethod method, string? reference, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        db.ChangeTracker.Clear();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await OrderPlacement.LockAsync(db, orderId, ct);
        var amount = await db.Set<Order>()
            .Where(o => o.Id == orderId && o.Source != OrderSource.Site)
            .Select(o => (decimal?)(o.TotalRial - o.RestRial))
            .SingleOrDefaultAsync(ct);
        if (amount is null || !await PayAsync(orderId, now, ct))
        {
            return false;
        }

        db.Add(OrderPayment.ByHand(orderId, method, reference, amount.Value, now));
        db.Add(new OrderEvent(orderId, OrderEventKind.Paid));
        audit.Record(new AuditEntry(
            "Order.Paid",
            nameof(Order),
            orderId,
            new Dictionary<string, string>(await OrderCode.ForAuditAsync(db, orderId, ct)) { ["method"] = method.ToString() }));
        await messages.AddPaidAsync(orderId, notifiesOwner: false, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    /// <summary>
    /// Notes that the rest of an order arrived outside the gateway, also for one of the site: whoever fetches a dress pays
    /// for it there (ADR-0026).
    /// </summary>
    /// <param name="orderId">Of the order.</param>
    /// <param name="amountRial">What the staff saw as the rest.</param>
    /// <param name="method">How.</param>
    /// <param name="reference">Of the transfer or the receipt, if there is one.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>False when it is not what is owed (any more).</returns>
    internal async Task<bool> TryPayRestByHandAsync(
        Guid orderId, decimal amountRial, ManualPaymentMethod method, string? reference, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await OrderPlacement.LockAsync(db, orderId, ct);
        if (!await PayRestAsync(orderId, amountRial, ct))
        {
            return false;
        }

        db.Add(OrderPayment.ByHand(orderId, method, reference, amountRial, clock.GetUtcNow(), isRest: true));
        db.Add(new OrderEvent(orderId, OrderEventKind.RestPaid));
        audit.Record(new AuditEntry(
            "Order.RestPaid",
            nameof(Order),
            orderId,
            new Dictionary<string, string>(await OrderCode.ForAuditAsync(db, orderId, ct)) { ["method"] = method.ToString() }));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    /// <summary>Only all of what is owed now: a return may have made it less since the buyer went to the gateway.</summary>
    /// <returns>False when it is not owed (any more).</returns>
    private async Task<bool> PayRestAsync(Guid orderId, decimal amountRial, CancellationToken ct) =>
        amountRial > 0 && await db.Set<Order>()
            .Where(Order.IsRestDue).Where(o => o.Id == orderId && o.RestRial == amountRial)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.RestRial, 0), ct) == 1;

    /// <returns>False when the order was paid or cancelled before, or expired and its stock is gone.</returns>
    private async Task<bool> PayAsync(Guid orderId, DateTimeOffset now, CancellationToken ct)
    {
        async Task<bool> PayFrom(OrderStatus status) => await db.Set<Order>()
            .Where(o => o.Id == orderId && o.Status == status)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Paid).SetProperty(o => o.PaidAt, now), ct) == 1;

        if (await PayFrom(OrderStatus.PendingPayment))
        {
            return true;
        }

        const string beforeStock = "BeforeStock";
        var transaction = db.Database.CurrentTransaction!;
        await transaction.CreateSavepointAsync(beforeStock, ct);
        if (await PayFrom(OrderStatus.Expired))
        {
            var lines = await db.Set<OrderLine>().AsNoTracking().Where(l => l.OrderId == orderId).ToListAsync(ct);
            if (await StockReservation.TakeAsync(db, cache, lines, ct))
            {
                return true;
            }
        }

        await transaction.RollbackToSavepointAsync(beforeStock, ct);
        return false;
    }

    /// <summary>Tells the gateway that the goods arrived, for one that pays the shop only then.</summary>
    /// <returns>False when it has to be told again.</returns>
    internal async Task<bool> ReportDeliveryAsync(OrderPayment payment, CancellationToken ct)
    {
        if (gateways.Named(payment.Gateway) is not { } gateway
            || payment.GatewayReturn is not { } returned
            || await ReadCredentialsAsync(gateway.Method, ct) is not { } credentials)
        {
            logger.LogError("Nobody can be told that the goods of payment {PaymentId} arrived", payment.Id);
            return false;
        }

        var code = await db.Set<Order>().Where(o => o.Id == payment.OrderId).Select(o => o.ReferenceCode).SingleAsync(ct);
        var products = await db.Set<OrderLine>().Where(l => l.OrderId == payment.OrderId).Select(l => l.ProductId).Distinct().ToListAsync(ct);
        var arrived = await db.Set<OrderEvent>()
            .Where(e => e.OrderId == payment.OrderId && e.Kind == OrderEventKind.Delivered)
            .MaxAsync(e => (DateTimeOffset?)e.CreatedAt, ct);
        return await gateway.ReportDeliveryAsync(
            new DeliveryReport(credentials, returned, code, arrived ?? clock.GetUtcNow(), [.. products.Select(ProductId)]), ct);
    }

    private static string ProductId(Guid id) => id.ToString("N");

    /// <summary>For a gateway that lends to the buyer: who buys what. The whole order, also when a part is paid now.</summary>
    /// <returns>Null without a mobile number, as an order of the staff may be.</returns>
    private async Task<PaymentPurchase?> DescribeAsync(Order order, CancellationToken ct)
    {
        if (!MobileNumber.TryNormalize(order.Mobile, out var mobile))
        {
            return null;
        }

        var lines = await (
            from line in db.Set<OrderLine>().AsNoTracking()
            where line.OrderId == order.Id
            join product in db.Set<ShopProduct>() on line.ProductId equals product.Id
            join category in db.Set<ShopCategory>() on product.CategoryId equals category.Id
            orderby line.LineNumber
            select new { Line = line, Category = category.Name }).ToListAsync(ct);
        var items = lines.Select(l =>
        {
            var isCounted = l.Line.SaleUnit == SaleUnit.Piece && l.Line.UnitPriceRial * l.Line.Quantity == l.Line.LineTotalRial;
            return new PaymentItem(
                ProductId(l.Line.ProductId),
                string.Join(" - ", new[] { l.Line.ProductName, l.Line.ColorName }.Where(part => !string.IsNullOrEmpty(part))),
                l.Category,
                isCounted ? decimal.ToInt32(l.Line.Quantity) : 1,
                isCounted ? l.Line.UnitPriceRial : l.Line.LineTotalRial);
        });

        // Not a secret: only the answer of the gateway pays. It says which order it is, for whoever reads its panel.
        var attempt = $"{order.ReferenceCode.Replace("-", string.Empty, StringComparison.Ordinal)}{RandomNumberGenerator.GetHexString(12)}";
        return new PaymentPurchase(attempt.ToLowerInvariant(), mobile, [.. items], order.DiscountRial, order.ShippingPriceRial);
    }

    private async Task<string?> ReadCredentialsAsync(OnlinePaymentMethod method, CancellationToken ct)
    {
        var settings = await db.Set<ShopSettings>().AsNoTracking().SingleOrDefaultAsync(ct);
        if (settings?.CredentialsOf(method) is not { } stored)
        {
            return null;
        }

        try
        {
            return GatewayCredentials.For(protection, tenantContext.TenantId!.Value, method).Unprotect(stored);
        }
        catch (CryptographicException e)
        {
            logger.LogError(e, "The gateway credentials cannot be decrypted; the owner has to enter them again");
            return null;
        }
    }
}
