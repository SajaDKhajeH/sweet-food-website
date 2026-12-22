using Microsoft.EntityFrameworkCore;
using Orak.Modules.Media.Domain;
using Orak.Persistence;

namespace Orak.Modules.Media.Services;

internal sealed class MediaUsageWriter(OrakDbContext db) : IMediaUsageWriter
{
    public async Task<bool> SetAsync(string ownerType, Guid ownerId, IEnumerable<Guid> assetIds, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("The usage of images is only recorded inside a transaction.");
        }

        var wanted = assetIds.ToHashSet();
        var stored = await db.Set<MediaUsage>()
            .Where(u => u.OwnerType == ownerType && u.OwnerId == ownerId)
            .ToListAsync(ct);

        // An image that is recorded already cannot have been deleted.
        var added = wanted.Except(stored.Select(u => u.MediaAssetId)).ToList();
        if (added.Count > 0)
        {
            // Changes nothing, but locks the images until the commit: a deletion waits, and then finds the usage.
            var locked = await db.Set<MediaAsset>()
                .Where(a => added.Contains(a.Id) && a.Status == MediaStatus.Ready && !a.IsDeleted)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.IsDeleted, a => a.IsDeleted), ct);
            if (locked != added.Count)
            {
                return false;
            }
        }

        db.RemoveRange(stored.Where(u => !wanted.Contains(u.MediaAssetId)));
        db.AddRange(added.Select(id => MediaUsage.Of(id, ownerType, ownerId)));
        return true;
    }
}
