using Orak.Modules.Studio.Automation;

namespace Orak.Web.Cms;

/// <summary>Follows the booking addresses of studios in their automation system.</summary>
internal sealed class BookingAddressWorker(BookingAddressRefresh refresh, TimeProvider clock, WorkerRuns runs, ILogger<BookingAddressWorker> logger)
    : PeriodicWorker(TimeSpan.FromMinutes(10), clock, runs, logger)
{
    protected override Task RunAsync(CancellationToken ct) => refresh.RunAsync(ct);
}
