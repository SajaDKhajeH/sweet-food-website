using Microsoft.EntityFrameworkCore;
using Orak.Modules.Content.Domain;
using Orak.Persistence;

namespace Orak.Modules.Content.Services;

internal sealed class OwnerContactReader(OrakDbContext db) : IOwnerContactReader
{
    public Task<OwnerContact?> FindAsync(CancellationToken ct) => db.Set<SiteSettings>().AsNoTracking()
        .Select(s => new OwnerContact(s.BusinessName, s.NotificationMobile))
        .SingleOrDefaultAsync(ct);
}
