using Orak.Modules.Shop.Services;

namespace Orak.Web.Cms;

/// <summary>Runs in this app only, so that every payment is asked about once a minute (SHOP.md §4).</summary>
internal sealed class PaymentReconciliationWorker(
    PaymentReconciliation reconciliation, PaymentWorkerHeartbeat heartbeat, TimeProvider clock, WorkerRuns runs, ILogger<PaymentReconciliationWorker> logger)
    : PeriodicWorker(TimeSpan.FromMinutes(1), clock, runs, logger)
{
    protected override async Task RunAsync(CancellationToken ct)
    {
        await reconciliation.RunAsync(ct);
        heartbeat.Beat();
    }
}
