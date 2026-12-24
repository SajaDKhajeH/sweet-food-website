using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Studio.Services;

/// <summary>Deletes film files that no film uses: replaced ones, those of deleted films and uploads nobody saved.</summary>
public sealed class FilmCleanup(IServiceScopeFactory scopes, ILogger<FilmCleanup> logger)
{
    /// <summary>A form may stay open for long after the upload.</summary>
    private static readonly TimeSpan KeepFor = TimeSpan.FromHours(24);

    public async Task RunAsync(CancellationToken ct)
    {
        IReadOnlyList<Guid> studios;
        await using (var scope = scopes.CreateAsyncScope())
        {
            studios = await scope.ServiceProvider.GetRequiredService<ITenantDirectory>().ListAsync(VerticalModule.Studio, ct);
        }

        foreach (var studio in studios)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                using var tenant = scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(studio);
                var used = await scope.ServiceProvider.GetRequiredService<OrakDbContext>().Set<Film>()
                    .Where(f => f.FileId != null).Select(f => f.FileId!.Value).ToHashSetAsync(ct);
                var deleted = scope.ServiceProvider.GetRequiredService<FilmStore>().DeleteUnused(used, KeepFor);
                if (deleted > 0)
                {
                    logger.LogInformation("{Count} unused film files of tenant {TenantId} deleted", deleted, studio);
                }
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                logger.LogError(e, "Film cleanup failed for tenant {TenantId}", studio);
            }
        }
    }
}
