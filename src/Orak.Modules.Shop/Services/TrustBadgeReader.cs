using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Caching;

namespace Orak.Modules.Shop.Services;

public sealed class TrustBadgeReader(OrakDbContext db, ITenantCache cache)
{
    private Task<TrustBadge?>? _badge;

    /// <returns>Null while the shop has none.</returns>
    public Task<TrustBadge?> FindAsync(CancellationToken ct) => _badge ??= ReadAsync(ct);

    // As a list, so that it is remembered too that there is none.
    private async Task<TrustBadge?> ReadAsync(CancellationToken ct) => (await cache.GetOrReadAsync(
            "trust-badge",
            token => db.Set<ShopSettings>().AsNoTracking()
                .Where(s => s.ENamadId != null && s.ENamadCode != null)
                .Select(s => new TrustBadge(s.ENamadId!, s.ENamadCode!))
                .ToListAsync(token),
            ct))
        .SingleOrDefault();
}
