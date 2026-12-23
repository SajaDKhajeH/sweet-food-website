using Orak.Modules.Forms.Services;

namespace Orak.Web.Cms;

/// <summary>Removes old messages with their mobile numbers. Every hour, for the reason of <see cref="MediaCleanupWorker"/>.</summary>
internal sealed class OutboxCleanupWorker(OutboxDispatcher dispatcher, TimeProvider clock, ILogger<OutboxCleanupWorker> logger)
    : PeriodicWorker(TimeSpan.FromHours(1), clock, logger)
{
    protected override Task RunAsync(CancellationToken ct) => dispatcher.CleanAsync(ct);
}
