using Microsoft.EntityFrameworkCore;
using Orak.Modules.Media.Services;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;

namespace Orak.Modules.Studio.Services;

internal sealed class StudioMediaOwnerNames(OrakDbContext db) : IMediaOwnerNames
{
    public async Task<IReadOnlyDictionary<Guid, string>> FindAsync(
        string ownerType, IReadOnlyCollection<Guid> ids, CancellationToken ct) => ownerType switch
        {
            nameof(Offering) => await db.Set<Offering>().Where(o => ids.Contains(o.Id))
                .Select(o => new { o.Id, o.Title }).ToDictionaryAsync(o => o.Id, o => o.Title, ct),
            nameof(PortfolioItem) => await db.Set<PortfolioItem>().Where(p => ids.Contains(p.Id))
                .Select(p => new { p.Id, p.Title }).ToDictionaryAsync(p => p.Id, p => p.Title, ct),
            nameof(Film) => await db.Set<Film>().Where(f => ids.Contains(f.Id))
                .Select(f => new { f.Id, f.Title }).ToDictionaryAsync(f => f.Id, f => f.Title, ct),
            nameof(TeamMember) => await db.Set<TeamMember>().Where(m => ids.Contains(m.Id))
                .Select(m => new { m.Id, m.Name }).ToDictionaryAsync(m => m.Id, m => m.Name, ct),
            _ => new Dictionary<Guid, string>(),
        };
}
