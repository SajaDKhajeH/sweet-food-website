using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Orak.Modules.Media.Domain;
using Orak.Modules.Media.Storage;
using Orak.Persistence;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Media.Services;

/// <summary>
/// Removes for good what left the library 30 days ago, and what an interrupted upload left behind as long ago.
/// </summary>
public sealed class MediaCleanup(IServiceScopeFactory scopes, TimeProvider clock, ILogger<MediaCleanup> logger)
{
    public static readonly TimeSpan KeepFor = TimeSpan.FromDays(30);

    public async Task RunAsync(CancellationToken ct)
    {
        var tenants = new List<Guid>();
        await using (var scope = scopes.CreateAsyncScope())
        {
            var directory = scope.ServiceProvider.GetRequiredService<ITenantDirectory>();
            foreach (var vertical in Enum.GetValues<Vertical>())
            {
                tenants.AddRange(await directory.ListAsync(vertical, ct));
            }
        }

        foreach (var tenant in tenants)
        {
            // One tenant or image that fails does not stop the others; the next run tries it again.
            try
            {
                await RunAsync(tenant, ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                logger.LogError(e, "Media cleanup failed for tenant {TenantId}", tenant);
            }
        }
    }

    private async Task RunAsync(Guid tenant, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        using var context = scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginScope(tenant);
        var db = scope.ServiceProvider.GetRequiredService<OrakDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();

        // Nothing changes an asset after its deletion, so the last change is the deletion.
        var limit = clock.GetUtcNow() - KeepFor;
        var due = await db.Set<MediaAsset>().AsNoTracking()
            .Where(a => (a.IsDeleted && a.UpdatedAt <= limit)
                || (a.Status == MediaStatus.Processing && a.CreatedAt <= limit))
            .Where(a => !db.Set<MediaUsage>().Any(u => u.MediaAssetId == a.Id))
            .OrderBy(a => a.Id)
            .Select(a => new { a.Id, a.StoragePath })
            .ToListAsync(ct);
        foreach (var asset in due)
        {
            try
            {
                // The row first, because the database refuses it when something uses the image after all. It deletes the
                // variants with it. The commit comes last: without the row nothing would know of the files any more.
                await using var transaction = await db.Database.BeginTransactionAsync(ct);
                await db.Set<MediaAsset>().Where(a => a.Id == asset.Id).ExecuteDeleteAsync(ct);
                storage.DeleteFolderOf(asset.StoragePath);
                await transaction.CommitAsync(ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                logger.LogError(e, "Media asset {MediaAssetId} of tenant {TenantId} could not be removed", asset.Id, tenant);
            }
        }

        if (due.Count > 0)
        {
            logger.LogInformation("Media cleanup went through {Count} images of tenant {TenantId}", due.Count, tenant);
        }
    }
}
