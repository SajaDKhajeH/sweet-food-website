using Orak.Modules.Studio.Services;

namespace Orak.Web.Cms;

/// <summary>Every hour, for the reason of <see cref="MediaCleanupWorker"/>.</summary>
internal sealed class FilmCleanupWorker(FilmCleanup cleanup, TimeProvider clock, WorkerRuns runs, ILogger<FilmCleanupWorker> logger)
    : PeriodicWorker(TimeSpan.FromHours(1), clock, runs, logger)
{
    protected override Task RunAsync(CancellationToken ct) => cleanup.RunAsync(ct);
}
