using Microsoft.EntityFrameworkCore;
using Orak.SharedKernel.Caching;

namespace Orak.Persistence.Caching;

internal sealed class CacheInvalidationPublisher(OrakDbContext db, TimeProvider clock) : ICacheInvalidationPublisher
{
    public void Publish(string tag)
    {
        // One unit of work needs one row, however many of its steps ask for it.
        if (!db.ChangeTracker.Entries<CacheInvalidation>().Any(e => e.State == EntityState.Added && e.Entity.Tag == tag))
        {
            db.Add(CacheInvalidation.Of(tag, clock.GetUtcNow()));
        }
    }
}
