using Microsoft.EntityFrameworkCore;
using Orak.Modules.Content.Domain;
using Orak.Persistence;

namespace Orak.Modules.Content.Services;

internal sealed class OwnerContactReader(OrakDbContext db) : IOwnerContactReader
{
    public async Task<OwnerContact?> FindAsync(CancellationToken ct) =>
        await db.Set<SiteSettings>().AsNoTracking()
            .Select(s => new { s.BusinessName, s.NotificationMobile, s.NotificationMobile2, s.NotificationMobile3 })
            .SingleOrDefaultAsync(ct) is { } stored
            ? new OwnerContact(
                stored.BusinessName,
                [.. new[] { stored.NotificationMobile, stored.NotificationMobile2, stored.NotificationMobile3 }.OfType<string>().Distinct()])
            : null;
}
