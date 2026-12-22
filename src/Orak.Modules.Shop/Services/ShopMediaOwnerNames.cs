using Microsoft.EntityFrameworkCore;
using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Services;

internal sealed class ShopMediaOwnerNames(OrakDbContext db) : IMediaOwnerNames
{
    public async Task<IReadOnlyDictionary<Guid, string>> FindAsync(
        string ownerType, IReadOnlyCollection<Guid> ids, CancellationToken ct) => ownerType switch
        {
            nameof(ShopProduct) => await db.Set<ShopProduct>().Where(p => ids.Contains(p.Id))
                .Select(p => new { p.Id, p.Name }).ToDictionaryAsync(p => p.Id, p => p.Name, ct),
            nameof(ShopCategory) => await db.Set<ShopCategory>().Where(c => ids.Contains(c.Id))
                .Select(c => new { c.Id, c.Name }).ToDictionaryAsync(c => c.Id, c => c.Name, ct),
            nameof(StorePage) => await db.Set<StorePage>().Where(p => ids.Contains(p.Id))
                .Select(p => new { p.Id, p.Title }).ToDictionaryAsync(p => p.Id, p => p.Title, ct),
            _ => new Dictionary<Guid, string>(),
        };
}
