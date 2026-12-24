using Microsoft.EntityFrameworkCore;
using Orak.Modules.Forms.Services;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Shop.Services;

/// <summary>What is stuck in the shops (F-PLT-13), for the SuperAdmin. Only counts, never a name, a number or an amount.</summary>
public sealed class ShopHealthService(
    OrakDbContext db, Outbox outbox, ITenantDirectory tenants, ITenantContext tenantContext, IPermissionGuard guard, TimeProvider clock)
{
    /// <summary>A message is sent within seconds, and tried again within minutes.</summary>
    internal static readonly TimeSpan LateAfter = TimeSpan.FromMinutes(10);

    /// <returns>Every shop that is not archived, those with a problem first.</returns>
    public async Task<Result<IReadOnlyList<ShopHealth>>> ListAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.ManagePlatform) is { IsSuccess: false } denied)
        {
            return Result.Failure<IReadOnlyList<ShopHealth>>(denied.Error!);
        }

        var now = clock.GetUtcNow();
        List<ShopHealth> shops = [];
        foreach (var id in await tenants.ListAsync(VerticalModule.Shop, ct))
        {
            if (await tenants.FindAsync(id, ct) is not { Status: not TenantStatus.Archived } tenant)
            {
                continue;
            }

            // Each shop is read as itself, so the query filter stays in charge.
            using var scope = tenantContext.BeginScope(id);
            var (failed, late) = await outbox.CountStuckAsync(now - OrderMessages.FailedShownFor, now - LateAfter, ct);
            shops.Add(new ShopHealth(
                id,
                tenant.Name,
                tenant.Status == TenantStatus.Active,
                failed,
                late,
                await db.Set<OrderPayment>().Where(OrderPayment.IsUnclear).Select(p => p.OrderId).Distinct().CountAsync(ct),
                await db.Set<Order>().MaxAsync(o => (DateTimeOffset?)o.CreatedAt, ct)));
        }

        return Result.Success<IReadOnlyList<ShopHealth>>(
        [
            .. shops.OrderByDescending(s => s.FailedMessages + s.LateMessages + s.UnclearPayments > 0).ThenBy(s => s.Name),
        ]);
    }
}
