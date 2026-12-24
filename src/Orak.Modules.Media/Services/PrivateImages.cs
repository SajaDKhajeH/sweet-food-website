using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Orak.Modules.Media.Domain;
using Orak.Modules.Media.Storage;
using Orak.Persistence;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Media.Services;

internal sealed class PrivateImages(
    OrakDbContext db, MediaService uploads, IFileStorage storage, ILogger<PrivateImages> logger) : IPrivateImages
{
    public Task<Result<Guid>> UploadAsync(string fileName, Stream content, CancellationToken ct) =>
        uploads.UploadAsync(fileName, content, isPrivate: true, ct);

    // Read each time and never kept: an image that was taken away is gone at once.
    public async Task<MediaFile?> OpenAsync(Guid id, string variant, bool acceptsWebp, CancellationToken ct)
    {
        var files = await db.Set<MediaAsset>().AsNoTracking()
            .Where(a => a.Id == id && a.IsPrivate && a.Status == MediaStatus.Ready && !a.IsDeleted)
            .SelectMany(a => a.Variants)
            .Where(v => v.Name == variant)
            .Select(v => new StoredFile(v.Id, v.Format, v.StoragePath))
            .ToListAsync(ct);
        if (StoredFile.Choose(files, acceptsWebp) is not { } file)
        {
            return null;
        }

        if (storage.OpenRead(file.StoragePath) is not { } content)
        {
            logger.LogError("The file of private image {MediaAssetId}, variant {Variant}, is missing", id, variant);
            return null;
        }

        return new MediaFile(file.Id, file.Format.ContentType(), content);
    }
}
