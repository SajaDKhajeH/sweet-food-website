namespace Orak.Web.Cms;

/// <summary>Does its work again and again, one run at a time, whatever happens to a run.</summary>
internal abstract class PeriodicWorker(TimeSpan interval, TimeProvider clock, WorkerRuns runs, ILogger logger) : BackgroundService
{
    protected abstract Task RunAsync(CancellationToken ct);

    protected sealed override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(interval, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await RunAsync(stoppingToken);
                runs.Finished(this);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                // The database may be back in a minute; an exception here would stop the whole app.
                logger.LogError(e, "A run of {Worker} failed", GetType().Name);
            }
        }
    }
}
