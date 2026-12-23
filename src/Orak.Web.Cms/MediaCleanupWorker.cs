using Orak.Modules.Media.Services;

namespace Orak.Web.Cms;

/// <summary>
/// Every hour, although once a day would do: IIS restarts the app more often than that, and each start begins the
/// interval anew.
/// </summary>
internal sealed class MediaCleanupWorker(MediaCleanup cleanup, TimeProvider clock, WorkerRuns runs, ILogger<MediaCleanupWorker> logger)
    : PeriodicWorker(TimeSpan.FromHours(1), clock, runs, logger)
{
    protected override Task RunAsync(CancellationToken ct) => cleanup.RunAsync(ct);
}
