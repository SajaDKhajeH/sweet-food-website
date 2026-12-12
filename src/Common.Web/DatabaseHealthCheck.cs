using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Orak.Persistence;

namespace Orak.Web.Common;

/// <summary>Ready only when the database is reachable and no migration is pending.</summary>
internal sealed class DatabaseHealthCheck(OrakDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!await db.Database.CanConnectAsync(cancellationToken))
        {
            return HealthCheckResult.Unhealthy("Database unreachable.");
        }

        var pending = await db.Database.GetPendingMigrationsAsync(cancellationToken);
        return pending.Any()
            ? HealthCheckResult.Unhealthy("Database has pending migrations.")
            : HealthCheckResult.Healthy();
    }
}
