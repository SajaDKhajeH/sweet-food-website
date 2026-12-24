using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Orak.Modules.Forms.Services;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Messaging;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Time;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// Tells everybody who waits for a size or colour that it is back, once (SHOP.md §12). It looks at the stock itself, so it
/// does not matter whether that came from the staff, a cancelled order or a return.
/// </summary>
public sealed class StockAlertDispatcher(IServiceScopeFactory scopes, TimeProvider clock, ILogger<StockAlertDispatcher> logger)
{
    /// <summary>Its text is in SHOP.md §10.</summary>
    public const string Template = "orak-size-back";

    /// <summary>The next run sends more.</summary>
    internal const int MaxPerRun = 200;

    /// <summary>After a season nobody waits any more, and the number is forgotten.</summary>
    internal static readonly TimeSpan Lifetime = TimeSpan.FromDays(90);

    /// <summary>In Tehran. Nobody wants to be woken by it.</summary>
    internal const int FirstHour = 9;

    internal const int LastHour = 22;

    public async Task RunAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (TehranTime.Of(now).Hour is < FirstHour or >= LastHour)
        {
            return;
        }

        IReadOnlyList<Guid> shops;
        await using (var scope = scopes.CreateAsyncScope())
        {
            shops = await scope.ServiceProvider.GetRequiredService<ITenantDirectory>().ListAsync(VerticalModule.Clothing, ct);
        }

        foreach (var shop in shops)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                using var tenant = scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(shop);
                await RunAsync(shop, scope.ServiceProvider, now, ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                // The other shops go on; the next run tries this one again.
                logger.LogError(e, "Stock alerts failed for tenant {TenantId}", shop);
            }
        }
    }

    private static async Task RunAsync(Guid shop, IServiceProvider services, DateTimeOffset now, CancellationToken ct)
    {
        var db = services.GetRequiredService<OrakDbContext>();
        var oldest = now - Lifetime;
        await db.Set<StockAlert>().Where(a => a.CreatedAt < oldest).ExecuteDeleteAsync(ct);
        var due = await (
            from a in db.Set<StockAlert>().AsNoTracking()
            join v in db.Set<ShopProductVariant>() on a.VariantId equals v.Id
            join p in ShopCatalogReader.Published(db) on v.ProductId equals p.Id
            where v.IsActive && v.StockQuantity >= p.MinQuantity && !db.Set<ShopSettings>().Any(s => !s.OffersStockAlerts)
            orderby a.CreatedAt, a.Id
            select new { a.Id, a.Mobile, a.VariantId, p.Name }).Take(MaxPerRun).ToListAsync(ct);
        if (due.Count == 0
            || await services.GetRequiredService<ITenantDirectory>().FindAsync(shop, ct) is not
            { Status: TenantStatus.Active, PrimaryHost: { } host })
        {
            return;
        }

        // The messages and the end of the waiting are one: nobody is told twice, and nobody is forgotten.
        var outbox = services.GetRequiredService<Outbox>();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var ids = due.Select(a => a.Id).ToList();
        if (await db.Set<StockAlert>().Where(a => ids.Contains(a.Id)).ExecuteDeleteAsync(ct) != ids.Count)
        {
            // Another process of the panel, while one takes over from the other, is at it. The next run does what is left.
            return;
        }

        foreach (var alert in due)
        {
            // Not related to an order, whose failed messages the staff looks after.
            outbox.Add(new SmsMessage(alert.Mobile, Template, $"https://{host}{ShopPath.Variant}{alert.VariantId:N}", Name: alert.Name));
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
