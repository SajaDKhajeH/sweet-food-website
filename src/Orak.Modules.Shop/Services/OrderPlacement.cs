using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Caching;

namespace Orak.Modules.Shop.Services;

/// <summary>Stores a new order together with the stock it takes, for the site and the staff alike.</summary>
internal static class OrderPlacement
{
    public const string CodePrefix = "SH";

    private const int MaxAttempts = 5;

    /// <param name="db">Of the tenant.</param>
    /// <param name="cache">Tells the site about the stock.</param>
    /// <param name="create">Makes the order with a new code; called again when that is taken.</param>
    /// <param name="alongside">Stages what belongs to the order; false gives the order up.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>Null when some of the stock is gone, when <paramref name="alongside"/> gave it up, or when an order of the same form is stored.</returns>
    public static async Task<Order?> StoreAsync(
        OrakDbContext db, ICacheInvalidationPublisher cache, Func<Order> create, Func<Order, Task<bool>> alongside, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            var order = create();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            try
            {
                if (!await StockReservation.TakeAsync(db, cache, order.Lines, ct))
                {
                    await transaction.RollbackAsync(ct);
                    return null;
                }

                db.Add(order);
                if (!await alongside(order))
                {
                    await transaction.RollbackAsync(ct);
                    db.ChangeTracker.Clear();
                    return null;
                }

                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return order;
            }
            catch (Exception e) when (DatabaseErrors.IsDeadlock(e))
            {
                // Nothing of it is stored, and the other side is through by now.
                db.ChangeTracker.Clear();
                if (attempt == MaxAttempts)
                {
                    throw;
                }
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync(ct);
                db.ChangeTracker.Clear();
                if (await db.Set<Order>().AnyAsync(o => o.CheckoutId == order.CheckoutId, ct))
                {
                    return null;
                }

                // Another order has this code; draw a new one.
                if (attempt == MaxAttempts
                    || !await db.Set<Order>().AnyAsync(o => o.ReferenceCode == order.ReferenceCode, ct))
                {
                    throw;
                }
            }
        }
    }

    /// <summary>Makes the others that want to change the order wait until the commit. Needs a transaction.</summary>
    public static Task LockAsync(OrakDbContext db, Guid orderId, CancellationToken ct) =>
        db.Set<Order>().Where(o => o.Id == orderId)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, o => o.Status), ct);
}
