using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Services;

/// <summary>The guide of lengths as buyers see it.</summary>
public sealed class LengthGuideReader(OrakDbContext db, ILogger<LengthGuideReader> logger)
{
    /// <returns>Null while the shop does not show the guide.</returns>
    public async Task<LengthGuideNumbers?> FindAsync(CancellationToken ct)
    {
        try
        {
            var stored = await db.Set<LengthGuide>().AsNoTracking()
                .Select(g => new { g.IsShown, g.NumbersJson })
                .SingleOrDefaultAsync(ct);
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
}
