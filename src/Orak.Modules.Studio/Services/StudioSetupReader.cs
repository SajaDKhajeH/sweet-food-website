using Microsoft.EntityFrameworkCore;
using Orak.Modules.Content.Services;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Publishing;

namespace Orak.Modules.Studio.Services;

public sealed class StudioSetupReader(OrakDbContext db, IOwnerContactReader contacts)
{
    public async Task<StudioSetup> GetAsync(CancellationToken ct) => new(
        await db.Set<Offering>().AnyAsync(o => o.Status == PublishStatus.Published, ct),
        await db.Set<PortfolioItem>().AnyAsync(p => p.Status == PublishStatus.Published, ct),
        await db.Set<Film>().AnyAsync(ct),
        await db.Set<StudioSettings>().AnyAsync(s => s.HeroTitle != null && s.HeroMediaId != null, ct),
        await db.Set<StudioSettings>().AnyAsync(s => s.AboutHtml != null, ct),
        await db.Set<Testimonial>().AnyAsync(t => t.IsShown, ct),
        await db.Set<CommonQuestion>().AnyAsync(q => q.IsShown, ct),
        (await contacts.FindAsync(ct))?.NotificationMobiles.Count > 0);
}
