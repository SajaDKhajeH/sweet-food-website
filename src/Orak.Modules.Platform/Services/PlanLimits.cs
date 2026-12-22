using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform.Services;

internal sealed class PlanLimits(OrakDbContext db, ITenantContext tenantContext) : IPlanLimits
{
    public async Task<int> GetAsync(string key, CancellationToken ct)
    {
        var tenantId = tenantContext.TenantId ?? throw new TenantIsolationException("Plan limits need a tenant.");
        var json = await (
            from subscription in db.Set<Subscription>()
            join plan in db.Set<Plan>() on subscription.PlanId equals plan.Id
            where subscription.TenantId == tenantId
            select plan.LimitsJson).SingleOrDefaultAsync(ct)
            ?? throw new InvalidOperationException($"Tenant {tenantId} has no plan.");

        using var limits = JsonDocument.Parse(json);
        return limits.RootElement.TryGetProperty(key, out var value) && value.TryGetInt32(out var limit)
            ? limit
            : throw new InvalidOperationException($"The plan of tenant {tenantId} has no limit '{key}'.");
    }
}
