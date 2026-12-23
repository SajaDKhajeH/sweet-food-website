using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Services;

public sealed class TrustBadgeReader(OrakDbContext db)
{
    private Task<TrustBadge?>? _badge;

    /// <returns>Null while the shop has none.</returns>
    public Task<TrustBadge?> FindAsync(CancellationToken ct) => _badge ??= db.Set<ShopSettings>().AsNoTracking()
        .Where(s => s.ENamadId != null && s.ENamadCode != null)
        .Select(s => new TrustBadge(s.ENamadId!, s.ENamadCode!))
        .SingleOrDefaultAsync(ct);
}
