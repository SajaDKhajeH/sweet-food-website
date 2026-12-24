using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Orak.Modules.Media.Domain;
using Orak.Modules.Media.Storage;
using Orak.Persistence;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Media.Services;

/// <summary>
/// Removes for good what left the library 30 days ago, what an interrupted upload left behind as long ago, and private
/// images that nothing shows any more.
/// </summary>
public sealed class MediaCleanup(IServiceScopeFactory scopes, TimeProvider clock, ILogger<MediaCleanup> logger)
{
    public static readonly TimeSpan KeepFor = TimeSpan.FromDays(30);

    /// <summary>
    /// Counted from the upload: long enough to finish the form it was made in. There is no library to bring a private
    /// image back from, and whoever takes one away wants it gone.
    /// </summary>
    public static readonly TimeSpan KeepUnusedPrivateFor = TimeSpan.FromDays(1);

    public async Task RunAsync(CancellationToken ct)
    {
        IReadOnlyList<Guid> tenants;
        await using (var scope = scopes.CreateAsyncScope())
        {
            tenants = await scope.ServiceProvider.GetRequiredService<ITenantDirectory>().ListAsync(VerticalModule.Core, ct);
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
        var privateLimit = clock.GetUtcNow() - KeepUnusedPrivateFor;
        var due = await db.Set<MediaAsset>().AsNoTracking()
            .Where(a => (a.IsDeleted && a.UpdatedAt <= limit)
                || (a.Status == MediaStatus.Processing && a.CreatedAt <= limit)
                || (a.IsPrivate && a.CreatedAt <= privateLimit))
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
