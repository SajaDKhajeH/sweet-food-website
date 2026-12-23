using Orak.Modules.Forms.Services;

namespace Orak.Web.Cms;

/// <summary>Runs in this app only (DEPLOYMENT.md §5).</summary>
internal sealed class OutboxWorker(OutboxDispatcher dispatcher, TimeProvider clock, WorkerRuns runs, ILogger<OutboxWorker> logger)
    : PeriodicWorker(TimeSpan.FromSeconds(10), clock, runs, logger)
{
    protected override Task RunAsync(CancellationToken ct) => dispatcher.RunAsync(ct);
}
