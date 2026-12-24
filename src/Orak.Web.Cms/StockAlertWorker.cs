using Orak.Modules.Shop.Services;

namespace Orak.Web.Cms;

/// <summary>Tells who waits for a size that it is back, in this app only so that everybody hears it once (SHOP.md §12).</summary>
internal sealed class StockAlertWorker(StockAlertDispatcher dispatcher, TimeProvider clock, WorkerRuns runs, ILogger<StockAlertWorker> logger)
    : PeriodicWorker(TimeSpan.FromMinutes(1), clock, runs, logger)
{
    protected override Task RunAsync(CancellationToken ct) => dispatcher.RunAsync(ct);
}
