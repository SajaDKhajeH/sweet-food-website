using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// Finishes what buyers left open: asks about payments whose buyer did not come back, and gives the stock of unpaid
/// orders back (SHOP.md §4). Also tells the gateways that want to know it that goods arrived.
/// </summary>
public sealed class PaymentReconciliation(
    IServiceScopeFactory scopes, TimeProvider clock, ILogger<PaymentReconciliation> logger)
{
    /// <summary>A gateway that hangs costs one shop its time, not all of them.</summary>
    private const int ShopsAtOnce = 4;

    /// <summary>After so many questions without an answer the rest of the shop waits for the next run.</summary>
    private const int MaxUnanswered = 3;

    /// <summary>In one run of one shop, so that a gateway that hangs does not hold up the questions about payments.</summary>
    private const int MaxReports = 3;

    /// <summary>For goods that arrived, when the gateway did not take that in.</summary>
    private static readonly TimeSpan ReportAgainAfter = TimeSpan.FromHours(1);

    public async Task RunAsync(CancellationToken ct)
    {
        IReadOnlyList<Guid> shops;
        await using (var scope = scopes.CreateAsyncScope())
        {
            shops = await scope.ServiceProvider.GetRequiredService<ITenantDirectory>().ListAsync(VerticalModule.Shop, ct);
        }

        await Parallel.ForEachAsync(
            shops,
            new ParallelOptions { MaxDegreeOfParallelism = ShopsAtOnce, CancellationToken = ct },
            async (shop, token) => await IsolateAsync(shop, () => RunAsync(shop, token), token));
    }

    private async Task RunAsync(Guid shop, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        List<OrderPayment> payments = [];
        await InShopAsync(shop, async services => payments = await services.GetRequiredService<OrakDbContext>()
            .Set<OrderPayment>().AsNoTracking()
            .Where(p => p.NextCheckAt <= now)
            .OrderBy(p => p.NextCheckAt)
            .ToListAsync(ct));
        var unanswered = 0;
        foreach (var payment in payments)
        {
            // Null when the check itself failed, which says nothing about the gateway.
            PaymentOutcome? outcome = null;
            await IsolateAsync(
                shop,
                () => InShopAsync(shop, async services => outcome = await CheckAsync(services, payment, now, ct)),
                ct);
            unanswered = outcome switch
            {
                PaymentOutcome.Unknown => unanswered + 1,
                null => unanswered,
                _ => 0,
            };
            if (unanswered == MaxUnanswered)
            {
                logger.LogWarning("The gateway of tenant {TenantId} gives no answers; the next run goes on", shop);
                break;
            }
        }

        List<Guid> orders = [];
        await InShopAsync(shop, async services => orders = await Overdue(services.GetRequiredService<OrakDbContext>(), now)
            .Select(o => o.Id).ToListAsync(ct));
        foreach (var order in orders)
        {
            await IsolateAsync(shop, () => InShopAsync(shop, services => ExpireAsync(services, order, now, ct)), ct);
        }

        List<OrderPayment> arrived = [];
        await InShopAsync(shop, async services => arrived = await services.GetRequiredService<OrakDbContext>()
            .Set<OrderPayment>().AsNoTracking()
            .Where(p => p.DeliveryReportAt <= now)
            .OrderBy(p => p.DeliveryReportAt)
            .Take(MaxReports)
            .ToListAsync(ct));
        foreach (var payment in arrived)
        {
            await IsolateAsync(shop, () => InShopAsync(shop, services => ReportDeliveryAsync(services, payment, now, ct)), ct);
        }
    }

    private async Task<PaymentOutcome> CheckAsync(
        IServiceProvider services, OrderPayment payment, DateTimeOffset now, CancellationToken ct)
    {
        var outcome = await services.GetRequiredService<PaymentService>().SettleAsync(payment, ct);
        if (outcome == PaymentOutcome.Succeeded)
        {
            return outcome;
        }

        var db = services.GetRequiredService<OrakDbContext>();
        var age = now - payment.CreatedAt;
        var isGivenUp = outcome == PaymentOutcome.Unknown && age >= PaymentSchedule.GiveUpAfter;
        var isOpen = payment.Status == OrderPaymentStatus.Pending
            && !isGivenUp
            && (outcome == PaymentOutcome.Unknown || age < PaymentSchedule.PaymentTime);
        var status = isOpen ? OrderPaymentStatus.Pending : OrderPaymentStatus.Failed;
        var next = isOpen
            ? PaymentSchedule.WhilePending(payment.CreatedAt, now)
            : PaymentSchedule.AfterFailure(payment.CreatedAt, now);
        var updated = await db.Set<OrderPayment>()
            .Where(p => p.Id == payment.Id && p.Status == payment.Status)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, status).SetProperty(p => p.NextCheckAt, next), ct);
        if (updated == 1 && isGivenUp && payment.Status == OrderPaymentStatus.Pending)
        {
            // Somebody has to look at the gateway: the buyer may have paid.
            await db.Set<OrderPayment>().Where(p => p.Id == payment.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.GivenUpAt, now), ct);
            db.Add(new OrderEvent(payment.OrderId, OrderEventKind.PaymentUnclear));
            logger.LogError("Payment {PaymentId} is given up: its gateway never said whether it was made", payment.Id);
            services.GetRequiredService<IAuditService>()
                .Record(new AuditEntry("OrderPayment.GivenUp", nameof(OrderPayment), payment.Id, await OrderCode.ForAuditAsync(db, payment.OrderId, ct)));
            await db.SaveChangesAsync(ct);
        }

        return outcome;
    }

    private static async Task ReportDeliveryAsync(
        IServiceProvider services, OrderPayment payment, DateTimeOffset now, CancellationToken ct)
    {
        var isAccepted = await services.GetRequiredService<PaymentService>().ReportDeliveryAsync(payment, ct);
        DateTimeOffset? next = isAccepted ? null : now + ReportAgainAfter;
        await services.GetRequiredService<OrakDbContext>().Set<OrderPayment>()
            .Where(p => p.Id == payment.Id && p.DeliveryReportAt != null)
            .ExecuteUpdateAsync(
                s => s.SetProperty(p => p.DeliveryReportAt, next)
                    .SetProperty(p => p.DeliveryReportedAt, isAccepted ? now : (DateTimeOffset?)null),
                ct);
    }

    private static async Task ExpireAsync(IServiceProvider services, Guid orderId, DateTimeOffset now, CancellationToken ct)
    {
        var db = services.GetRequiredService<OrakDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var expired = await Overdue(db, now).Where(o => o.Id == orderId)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Expired), ct);
        if (expired == 0)
        {
            // Paid in the meantime.
            return;
        }

        var lines = await db.Set<OrderLine>().AsNoTracking().Where(l => l.OrderId == orderId).ToListAsync(ct);
        await StockReservation.ReturnAsync(db, services.GetRequiredService<ICacheInvalidationPublisher>(), lines, ct);
        db.Add(new OrderEvent(orderId, OrderEventKind.Expired));
        services.GetRequiredService<IAuditService>().Record(new AuditEntry(
            "Order.Expired", nameof(Order), orderId, await OrderCode.ForAuditAsync(db, orderId, ct)));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    /// <summary>Orders whose time is over, except while a payment of them is not decided.</summary>
    private static IQueryable<Order> Overdue(OrakDbContext db, DateTimeOffset now) => db.Set<Order>()
        .Where(o => o.Status == OrderStatus.PendingPayment && o.ReservedUntil <= now
            && !db.Set<OrderPayment>().Any(p => p.OrderId == o.Id && p.Status == OrderPaymentStatus.Pending));

    private async Task InShopAsync(Guid shop, Func<IServiceProvider, Task> action)
    {
        await using var scope = scopes.CreateAsyncScope();
        using var tenant = scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(shop);
        await action(scope.ServiceProvider);
    }

    /// <summary>One order or shop that fails does not stop the others; the next run tries it again.</summary>
    private async Task IsolateAsync(Guid shop, Func<Task> action, CancellationToken ct)
    {
        try
        {
            await action();
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            logger.LogError(e, "Payment reconciliation failed for tenant {TenantId}", shop);
        }
    }
}
