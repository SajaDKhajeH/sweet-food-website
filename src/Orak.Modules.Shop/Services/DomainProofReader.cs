using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Caching;

namespace Orak.Modules.Shop.Services;

/// <summary>The code by which e-Namad sees that a shop owns its domain (SHOP.md §7).</summary>
public sealed class DomainProofReader(OrakDbContext db, ITenantCache cache)
{
    /// <returns>Null while the shop has none.</returns>
    // As a list, so that it is remembered too that there is none.
    public async Task<string?> FindAsync(CancellationToken ct) => (await cache.GetOrReadAsync(
            "domain-proof",
            token => db.Set<ShopSettings>().AsNoTracking()
                .Where(s => s.ENamadProof != null)
                .Select(s => s.ENamadProof!)
                .ToListAsync(token),
            ct))
        .SingleOrDefault();
}
