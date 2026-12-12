using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Orak.Persistence;

// EF caches one model per context type; the module list is part of the model's identity.
internal sealed class OrakModelCacheKeyFactory : IModelCacheKeyFactory
{
    public object Create(DbContext context, bool designTime) =>
        (context.GetType(), ((OrakDbContext)context).ModelOptions.CacheKey, designTime);
}
