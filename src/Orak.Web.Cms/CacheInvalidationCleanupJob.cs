using Microsoft.EntityFrameworkCore;
using Orak.Persistence;
using Orak.Persistence.Caching;

namespace Orak.Web.Cms;

/// <summary>Removes what the public app has long read (ADR-0014). Every hour, for the reason of <see cref="MediaCleanupWorker"/>.</summary>
internal sealed class CacheInvalidationCleanupJob(
    IServiceScopeFactory scopes, TimeProvider clock, WorkerRuns runs, ILogger<CacheInvalidationCleanupJob> logger)
    : PeriodicWorker(TimeSpan.FromHours(1), clock, runs, logger)
{
    private static readonly TimeSpan KeepFor = TimeSpan.FromHours(24);

    private readonly TimeProvider _clock = clock;

    protected override Task RunAsync(CancellationToken ct) => CleanAsync(ct);

    internal async Task CleanAsync(CancellationToken ct)
    {
        var limit = _clock.GetUtcNow() - KeepFor;
        await using var scope = scopes.CreateAsyncScope();

        // Across tenants (MULTITENANCY.md §4).
        await scope.ServiceProvider.GetRequiredService<OrakDbContext>().Set<CacheInvalidation>()
            .IgnoreQueryFilters().Where(c => c.CreatedAt < limit).ExecuteDeleteAsync(ct);
    }
}
