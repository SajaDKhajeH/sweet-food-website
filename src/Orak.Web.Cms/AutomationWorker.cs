using Orak.Modules.Studio.Automation;

namespace Orak.Web.Cms;

/// <summary>Hands new requests of studios over to their automation system, in this app only so that each goes once.</summary>
internal sealed class AutomationWorker(AutomationDispatcher dispatcher, TimeProvider clock, WorkerRuns runs, ILogger<AutomationWorker> logger)
    : PeriodicWorker(TimeSpan.FromMinutes(1), clock, runs, logger)
{
    protected override Task RunAsync(CancellationToken ct) => dispatcher.RunAsync(ct);
}
