using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;

namespace Orak.Modules.Platform.Services;

/// <summary>
/// The help opens at any moment, also while the page below it reads. So this has a scope, and with it a database
/// context, of its own.
/// </summary>
internal sealed class SupportContactReader(IServiceScopeFactory scopes, ILogger<SupportContactReader> logger) : ISupportContactReader
{
    public async Task<SupportContact?> FindAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        try
        {
            return await scope.ServiceProvider.GetRequiredService<OrakDbContext>().Set<PlatformSettings>().AsNoTracking()
                .Where(s => s.SupportPhone != null || s.SupportLink != null)
                .Select(s => new SupportContact(s.SupportPhone, s.SupportLink))
                .SingleOrDefaultAsync(ct);
        }
        catch (DbException e) when (!ct.IsCancellationRequested)
        {
            // Such as a new version whose migration is still to come. The rest of the help works without it.
            logger.LogWarning(e, "The support contact cannot be read, so none is shown");
            return null;
        }
    }
}
