using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// Finishes what buyers left open: asks about payments whose buyer did not come back, and gives the stock of unpaid
/// orders back (SHOP.md §4).
/// </summary>
public sealed class PaymentReconciliation(
    IServiceScopeFactory scopes, TimeProvider clock, ILogger<PaymentReconciliation> logger)
{
    /// <summary>Until then the buyer is most likely still paying.</summary>
    private static readonly TimeSpan FirstCheck = TimeSpan.FromMinutes(2);

    public async Task RunAsync(CancellationToken ct)
    {
        IReadOnlyList<Guid> shops;
        await using (var scope = scopes.CreateAsyncScope())
        {
            shops = await scope.ServiceProvider.GetRequiredService<ITenantDirectory>().ListAsync(Vertical.Shop, ct);
        }

        foreach (var shop in shops)
        {
            await IsolateAsync(shop, () => RunAsync(shop, ct), ct);
        }
    }

    private async Task RunAsync(Guid shop, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        List<OrderPayment> payments = [];
        await InShopAsync(shop, async services => payments = await services.GetRequiredService<OrakDbContext>()
            .Set<OrderPayment>().AsNoTracking()
            .Where(p => p.Status == OrderPaymentStatus.Pending && p.CreatedAt <= now - FirstCheck)
            .OrderBy(p => p.CreatedAt)
            .ToListAsync(ct));
        foreach (var payment in payments)
        {
            await IsolateAsync(shop, () => InShopAsync(shop, services => CheckAsync(services, payment, now, ct)), ct);
        }

        List<Guid> orders = [];
        await InShopAsync(shop, async services => orders = await Overdue(services.GetRequiredService<OrakDbContext>(), now)
            .Select(o => o.Id).ToListAsync(ct));
        foreach (var order in orders)
        {
            await IsolateAsync(shop, () => InShopAsync(shop, services => ExpireAsync(services, order, now, ct)), ct);
        }
    }

    private static async Task CheckAsync(IServiceProvider services, OrderPayment payment, DateTimeOffset now, CancellationToken ct)
    {
        var outcome = await services.GetRequiredService<PaymentService>().SettleAsync(payment, ct);
        if (outcome == PaymentOutcome.NotPaid && payment.CreatedAt <= now - PaymentService.PaymentTime)
        {
            await services.GetRequiredService<OrakDbContext>().Set<OrderPayment>()
                .Where(p => p.Id == payment.Id && p.Status == OrderPaymentStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, OrderPaymentStatus.Failed), ct);
        }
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
        services.GetRequiredService<IAuditService>().Record(new AuditEntry("Order.Expired", nameof(Order), orderId));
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
