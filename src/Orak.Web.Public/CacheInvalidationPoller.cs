using Microsoft.EntityFrameworkCore;
using Orak.Modules.Platform.Services;
using Orak.Persistence;
using Orak.Persistence.Caching;
using Orak.SharedKernel.Caching;

namespace Orak.Web.Public;

/// <summary>Reads every 2 seconds what was changed, mostly by the CMS, and forgets the pages and data of that tenant (ADR-0014).</summary>
internal sealed class CacheInvalidationPoller(
    IServiceScopeFactory scopes, PageCache pages, TimeProvider clock, ILogger<CacheInvalidationPoller> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Rows get their id before they become visible, so one with a lower id can still appear after this row. Longer than
    /// any transaction lasts.
    /// </summary>
    private static readonly TimeSpan SettlesAfter = TimeSpan.FromMinutes(2);

    /// <summary>Rows that were handled, with the moment they were first seen; those up to <see cref="_settled"/> excepted.</summary>
    private readonly Dictionary<long, long> _seen = [];

    /// <summary>No row up to this id is still to come. Null before the first reading.</summary>
    private long? _settled;

    private bool _isFailing;

    /// <summary>One reading. Never two at once.</summary>
    internal async Task PollAsync(CancellationToken ct)
    {
        var start = clock.GetTimestamp();
        await using var scope = scopes.CreateAsyncScope();

        // Across tenants; each row is about its own tenant only (MULTITENANCY.md §4).
        var log = scope.ServiceProvider.GetRequiredService<OrakDbContext>().Set<CacheInvalidation>().IgnoreQueryFilters().AsNoTracking();
        if (_settled is null)
        {
            // No page is remembered yet, but Redis may hold data from before the start. What is younger than the limit may
            // have neighbours that are not visible yet.
            var limit = clock.GetUtcNow() - SettlesAfter - TenantCache.Lifetime;
            _settled = await log.Where(c => c.CreatedAt < limit).MaxAsync(c => (long?)c.Id, ct) ?? 0;
        }

        var rows = await log.Where(c => c.Id > _settled).OrderBy(c => c.Id).Select(c => new { c.Id, c.TenantId, c.Tag }).ToListAsync(ct);
        foreach (var tenant in rows.Where(r => !_seen.ContainsKey(r.Id)).GroupBy(r => r.TenantId))
        {
            if (tenant.Any(r => r.Tag == CacheTags.Domains))
            {
                scope.ServiceProvider.GetRequiredService<IDomainResolver>().Forget(tenant.Key);
            }

            await pages.ForgetAsync(tenant.Key);
        }

        foreach (var row in rows)
        {
            _seen.TryAdd(row.Id, start);
        }

        foreach (var id in _seen.Where(s => clock.GetElapsedTime(s.Value, start) > SettlesAfter).Select(s => s.Key).ToList())
        {
            _settled = Math.Max(_settled.Value, id);
            _seen.Remove(id);
        }

        pages.SetUpToDate(start);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);
        do
        {
            try
            {
                await PollAsync(stoppingToken);
                if (_isFailing)
                {
                    _isFailing = false;
                    logger.LogInformation("The caches are in use again");
                }
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                // Once, not every 2 seconds. Without news the pages are made anew for each visitor.
                if (!_isFailing)
                {
                    _isFailing = true;
                    logger.LogError(e, "Changes cannot be read, so the caches are not used");
                }
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
