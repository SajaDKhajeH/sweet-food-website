using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Discounts;

/// <summary>The discounts of the shop for the pages of the site. Reads them once for a request.</summary>
public sealed class DiscountReader(OrakDbContext db, TimeProvider clock, ILogger<DiscountReader> logger)
{
    private IReadOnlyList<DiscountRule>? _rules;
    private IReadOnlyList<DiscountRule> _live = [];
    private DateTimeOffset _now;

    /// <returns>Whether some product may be on sale now.</returns>
    public async Task<bool> HasSalesAsync(CancellationToken ct) =>
        (await LiveAsync(ct)).Any(r => r.Kind == DiscountKind.ProductSale && (r.Scope == DiscountScope.All || r.TargetIds.Count > 0));

    /// <returns>Whether there is a code that somebody could type now.</returns>
    public Task<bool> HasCodesAsync(CancellationToken ct) => OrWithoutTableAsync(
        () => Open(db, clock.GetUtcNow()).AnyAsync(d => d.Kind == DiscountKind.Code && (d.StartsAt == null || d.StartsAt <= clock.GetUtcNow()), ct),
        false);

    /// <returns>When a discount begins or ends next: until then every page of the shop says the same (R-13).</returns>
    public async Task<DateTimeOffset?> NextChangeAsync(CancellationToken ct)
    {
        await LiveAsync(ct);
        return _rules!.SelectMany(r => new[] { r.StartsAt, r.EndsAt }).Where(t => t > _now).Min();
    }

    /// <returns>Those of a product, a quantity or a cart that count now. The codes are found one by one.</returns>
    internal async Task<IReadOnlyList<DiscountRule>> LiveAsync(CancellationToken ct)
    {
        if (_rules is null)
        {
            _now = clock.GetUtcNow();
            _rules = await OrWithoutTableAsync(() => ReadAsync(db, _now, ct), []);
            _live = [.. _rules.Where(r => r.IsLive(_now))];
        }

        return _live;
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
