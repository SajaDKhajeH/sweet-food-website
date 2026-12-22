using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Orak.Modules.Media.Domain;
using Orak.Modules.Media.Storage;
using Orak.Persistence;

namespace Orak.Modules.Media.Services;

internal sealed class MediaReader(OrakDbContext db, IFileStorage storage, ILogger<MediaReader> logger) : IMediaReader
{
    private IQueryable<MediaAsset> Shown =>
        db.Set<MediaAsset>().AsNoTracking().Where(a => a.Status == MediaStatus.Ready && !a.IsDeleted);

    public async Task<IReadOnlyDictionary<Guid, MediaImage>> FindAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, MediaImage>();
        }

        return await Shown
            .Where(a => ids.Contains(a.Id))
            .Select(a => new MediaImage(a.Id, a.Width, a.Height, a.AltText))
            .ToDictionaryAsync(image => image.Id, ct);
    }

    public async Task<MediaFile?> OpenAsync(Guid id, string variant, bool acceptsWebp, CancellationToken ct)
    {
        var files = await Shown
            .Where(a => a.Id == id)
            .SelectMany(a => a.Variants)
            .Where(v => v.Name == variant)
            .Select(v => new { v.Id, v.Format, v.StoragePath })
            .ToListAsync(ct);

        // The other format comes second either way: a WebP upload has no other.
        var file = files.OrderByDescending(f => f.Format == MediaFormat.Webp == acceptsWebp).FirstOrDefault();
        if (file is null)
        {
            return null;
        }

        if (storage.OpenRead(file.StoragePath) is not { } content)
        {
            logger.LogError("The file of media asset {MediaAssetId}, variant {Variant}, is missing", id, variant);
            return null;
        }

        return new MediaFile(file.Id, file.Format.ContentType(), content);
    }
}
