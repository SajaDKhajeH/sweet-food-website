using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Caching;

namespace Orak.Modules.Platform.Services;

internal sealed class FooterCreditReader(OrakDbContext db, ITenantCache cache, ILogger<FooterCreditReader> logger) : IFooterCreditReader
{
    public async Task<FooterCredit?> FindAsync(CancellationToken ct)
    {
        try
        {
            // As a list, so that it is remembered too that there is none.
            return (await cache.GetOrReadAsync(
                    "footer-credit",
                    token => db.Set<PlatformSettings>().AsNoTracking()
                        .Select(s => new FooterCredit(s.FooterCreditText, s.FooterCreditLink)).ToListAsync(token),
                    ct))
                .SingleOrDefault();
        }
        catch (DbException e) when (!ct.IsCancellationRequested)
        {
            // Such as a new version whose migration is still to come. This line is not worth a page of a shop.
            logger.LogWarning(e, "The footer credit cannot be read, so the default is shown");
            return null;
        }
    }
}
