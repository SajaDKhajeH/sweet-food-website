using Orak.Modules.Shop.Services;

namespace Orak.Web.Cms;

/// <summary>Runs in this app only, so that every payment is asked about once a minute (SHOP.md §4).</summary>
internal sealed class PaymentReconciliationWorker(
    PaymentReconciliation reconciliation, TimeProvider clock, ILogger<PaymentReconciliationWorker> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await reconciliation.RunAsync(stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                // The database may be back in a minute; an exception here would stop the whole app.
                logger.LogError(e, "Payment reconciliation failed");
            }
        }
    }
}
