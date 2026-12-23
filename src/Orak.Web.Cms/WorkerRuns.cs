using System.Collections.Concurrent;

namespace Orak.Web.Cms;

/// <summary>When each background job last finished a run since the app started, for the health page of the platform.</summary>
internal sealed class WorkerRuns(TimeProvider clock)
{
    private readonly ConcurrentDictionary<Type, DateTimeOffset> _runs = new();

    public void Finished(PeriodicWorker worker) => _runs[worker.GetType()] = clock.GetUtcNow();

    /// <returns>Null when it has not finished one yet.</returns>
    public DateTimeOffset? LastOf<TWorker>()
        where TWorker : PeriodicWorker => _runs.TryGetValue(typeof(TWorker), out var at) ? at : null;
}
