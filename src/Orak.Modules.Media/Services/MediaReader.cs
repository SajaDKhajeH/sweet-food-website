using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Orak.Modules.Media.Domain;
using Orak.Modules.Media.Storage;
using Orak.Persistence;
using Orak.SharedKernel.Caching;

namespace Orak.Modules.Media.Services;

internal sealed class MediaReader(
    OrakDbContext db, IFileStorage storage, ITenantCache cache, ILogger<MediaReader> logger) : IMediaReader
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
        // Null for none, so that addresses somebody makes up do not fill the memory.
        var files = await cache.GetOrReadAsync(
            $"media:{id:N}:{variant}",
            async token => await Shown
                .Where(a => a.Id == id)
                .SelectMany(a => a.Variants)
                .Where(v => v.Name == variant)
                .Select(v => new FileRow(v.Id, v.Format, v.StoragePath))
                .ToListAsync(token) is { Count: > 0 } found ? found : null,
            ct);

        // The other format comes second either way: a WebP upload has no other.
        var file = files?.OrderByDescending(f => f.Format == MediaFormat.Webp == acceptsWebp).FirstOrDefault();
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

    private sealed record FileRow(Guid Id, MediaFormat Format, string StoragePath);
}
