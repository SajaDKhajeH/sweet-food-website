using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Orak.Web.Cms;

/// <summary>
/// Tells whether open payments are still looked after: without that the stock of unpaid orders stays reserved, and nobody
/// would notice (DEPLOYMENT.md §7).
/// </summary>
internal sealed class PaymentWorkerHeartbeat(TimeProvider clock) : IHealthCheck
{
    /// <summary>The worker runs every minute; a run with a slow gateway takes longer.</summary>
    internal static readonly TimeSpan MaxSilence = TimeSpan.FromMinutes(10);

    // Counted from the start of the app at first.
    private long _lastTicks = clock.GetUtcNow().UtcTicks;

    /// <summary>A run was finished.</summary>
    public void Beat() => Interlocked.Exchange(ref _lastTicks, clock.GetUtcNow().UtcTicks);

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(clock.GetUtcNow().UtcTicks - Interlocked.Read(ref _lastTicks) <= MaxSilence.Ticks
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("The payment reconciliation has not finished a run for too long."));
}
