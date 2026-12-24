using Microsoft.EntityFrameworkCore;
using Orak.Modules.Media.Domain;
using Orak.Persistence;

namespace Orak.Modules.Media.Services;

internal sealed class MediaUsageWriter(OrakDbContext db) : IMediaUsageWriter
{
    public async Task<bool> SetAsync(
        string ownerType, Guid ownerId, IEnumerable<Guid> assetIds, CancellationToken ct, bool arePrivate = false)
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
        var added = wanted.Except(stored.Select(u => u.MediaAssetId)).Order().ToList();
        foreach (var id in added)
        {
            // Changes nothing, but locks the image until the commit: a deletion waits, and then finds the usage. One by
            // one in the sequence of their ids, so that two saves cannot block each other.
            var locked = await db.Set<MediaAsset>()
                .Where(a => a.Id == id && a.Status == MediaStatus.Ready && !a.IsDeleted && a.IsPrivate == arePrivate)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.IsDeleted, a => a.IsDeleted), ct);
            if (locked == 0)
            {
                return false;
            }
        }

        db.RemoveRange(stored.Where(u => !wanted.Contains(u.MediaAssetId)));
        db.AddRange(added.Select(id => MediaUsage.Of(id, ownerType, ownerId)));
        return true;
    }
}
