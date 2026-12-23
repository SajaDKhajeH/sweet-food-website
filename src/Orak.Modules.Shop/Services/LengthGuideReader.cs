using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Caching;

namespace Orak.Modules.Shop.Services;

/// <summary>The guide of lengths as buyers see it.</summary>
public sealed class LengthGuideReader(OrakDbContext db, ITenantCache cache, ILogger<LengthGuideReader> logger)
{
    /// <returns>Null while the shop does not show the guide.</returns>
    public async Task<LengthGuideNumbers?> FindAsync(CancellationToken ct)
    {
        try
        {
            // As a list, so that it is remembered too that there is none.
            var stored = (await cache.GetOrReadAsync(
                    "length-guide",
                    token => db.Set<LengthGuide>().AsNoTracking().Select(g => new GuideRow(g.IsShown, g.NumbersJson)).ToListAsync(token),
                    ct))
                .SingleOrDefault();
            return stored is null ? LengthGuideNumbers.First
                : stored.IsShown ? LengthGuideNumbers.FromJson(stored.NumbersJson)
                : null;
        }
        catch (DbException e) when (!ct.IsCancellationRequested)
        {
            // Such as a new version whose migration is still to come. The guide is not worth the page of a product.
            logger.LogWarning(e, "The numbers of the length guide cannot be read, so the first ones are used");
            return LengthGuideNumbers.First;
        }
    }

    private sealed record GuideRow(bool IsShown, string NumbersJson);
}
