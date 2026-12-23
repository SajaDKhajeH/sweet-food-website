using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Caching;

namespace Orak.Modules.Shop.Discounts;

/// <summary>The discounts of the shop for the pages of the site. Reads them once for a request.</summary>
public sealed class DiscountReader(
    OrakDbContext db, ITenantCache cache, TimeProvider clock, ILogger<DiscountReader> logger)
{
    private IReadOnlyList<DiscountRule>? _live;
    private IReadOnlyList<DiscountRule>? _shownRules;
    private IReadOnlyList<DiscountRule> _shown = [];
    private DateTimeOffset _shownAt;

    /// <returns>Whether some product may be on sale now.</returns>
    public async Task<bool> HasSalesAsync(CancellationToken ct) =>
        (await ShownAsync(ct)).Any(r => r.Kind == DiscountKind.ProductSale && (r.Scope == DiscountScope.All || r.TargetIds.Count > 0));

    /// <returns>Whether there is a code that somebody could type now.</returns>
    public Task<bool> HasCodesAsync(CancellationToken ct) => OrWithoutTableAsync(
        () => Open(db, clock.GetUtcNow()).AnyAsync(d => d.Kind == DiscountKind.Code && (d.StartsAt == null || d.StartsAt <= clock.GetUtcNow()), ct),
        false);

    /// <returns>When a discount begins or ends next: until then every page of the shop says the same (R-13).</returns>
    public async Task<DateTimeOffset?> NextChangeAsync(CancellationToken ct)
    {
        await ShownAsync(ct);
        return _shownRules!.SelectMany(r => new[] { r.StartsAt, r.EndsAt }).Where(t => t > _shownAt).Min();
    }

    /// <returns>
    /// Those of a product, a quantity or a cart that count now, for what somebody pays. The codes are found one by one.
    /// </returns>
    internal async Task<IReadOnlyList<DiscountRule>> LiveAsync(CancellationToken ct)
    {
        if (_live is null)
        {
            var now = clock.GetUtcNow();
            _live = [.. (await OrWithoutTableAsync(() => ReadAsync(db, now, ct), [])).Where(r => r.IsLive(now))];
        }

        return _live;
    }

    /// <returns>The same for a page that only shows prices: remembered, so they may be some seconds old.</returns>
    internal async Task<IReadOnlyList<DiscountRule>> ShownAsync(CancellationToken ct)
    {
        if (_shownRules is null)
        {
            _shownAt = clock.GetUtcNow();
            _shownRules = await OrWithoutTableAsync(
                () => cache.GetOrReadAsync("discounts", token => ReadAsync(db, _shownAt, token), ct), []);
            _shown = [.. _shownRules.Where(r => r.IsLive(_shownAt))];
        }

        return _shown;
    }

    /// <returns>All but the codes that count at a moment or later.</returns>
    internal static async Task<IReadOnlyList<DiscountRule>> ReadAsync(OrakDbContext db, DateTimeOffset now, CancellationToken ct) =>
        (await Open(db, now).AsSplitQuery()
            .Include(d => d.Tiers).Include(d => d.Targets)
            .Where(d => d.Kind != DiscountKind.Code)
            .ToListAsync(ct))
        .ConvertAll(DiscountRule.Of);

    private static IQueryable<Discount> Open(OrakDbContext db, DateTimeOffset now) =>
        db.Set<Discount>().AsNoTracking().Where(d => d.IsActive && (d.EndsAt == null || d.EndsAt > now));

    /// <summary>A new version is there before its migration: the shop goes on without discounts then.</summary>
    private async Task<T> OrWithoutTableAsync<T>(Func<Task<T>> read, T without)
    {
        try
        {
            return await read();
        }
        catch (Exception e) when (DatabaseErrors.IsMissingTable(e))
        {
            logger.LogWarning(e, "The table of the discounts is not there yet, so there are none");
            return without;
        }
    }
}
