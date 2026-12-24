using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Orak.Modules.Media.Domain;
using Orak.Modules.Media.Imaging;
using Orak.Modules.Media.Storage;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;

namespace Orak.Modules.Media.Services;

internal sealed class MediaService(
    OrakDbContext db,
    IPermissionGuard guard,
    ICurrentUser currentUser,
    UploadRateLimit rateLimit,
    ImageProcessor processor,
    IFileStorage storage,
    IOptions<MediaOptions> options,
    TimeProvider clock) : IMediaService
{
    public Task<Result<Guid>> UploadAsync(string fileName, Stream content, CancellationToken ct) =>
        UploadAsync(fileName, content, isPrivate: false, ct);

    internal async Task<Result<Guid>> UploadAsync(string fileName, Stream content, bool isPrivate, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(content);
        if (guard.Require(Permission.EditMedia) is { IsSuccess: false } denied)
        {
            return Result.Failure<Guid>(denied.Error!);
        }

        if (!rateLimit.TryUse(currentUser.UserId!.Value))
        {
            return Result.Failure<Guid>(MediaErrors.TooManyUploads);
        }

        if (await ReadAsync(content, options.Value.MaxUploadMb * 1024 * 1024, ct) is not { } upload)
        {
            return Result.Failure<Guid>(MediaErrors.TooLarge);
        }

        var processed = await processor.ProcessAsync(upload, ct);
        return processed.IsSuccess
            ? Result.Success(await StoreAsync(fileName, upload, processed.Value, isPrivate, ct))
            : Result.Failure<Guid>(processed.Error!);
    }

    /// <summary>The whole content, or <c>null</c> as soon as it proves longer than allowed.</summary>
    private static async Task<byte[]?> ReadAsync(Stream content, int maxBytes, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private async Task<Guid> StoreAsync(
        string fileName, byte[] upload, ProcessedImage image, bool isPrivate, CancellationToken ct)
    {
        var id = Guid.CreateVersion7();
        var now = clock.GetUtcNow();
        string PathOf(string variant, MediaFormat format) => StoragePath.For(now, id, variant, format.Extension());

        var asset = MediaAsset.Start(
            id,
            fileName,
            image.Format,
            image.Width,
            image.Height,
            Convert.ToHexStringLower(SHA256.HashData(upload)),
            PathOf(MediaVariantName.Original, image.Format),
            isPrivate);
        db.ChangeTracker.Clear();
        db.Add(asset);
        await db.SaveChangesAsync(ct);

        var variants = new List<MediaVariant>();
        foreach (var file in image.Files)
        {
            var path = PathOf(file.Variant, file.Format);
            await storage.SaveAsync(path, new MemoryStream(file.Content, writable: false), ct);
            variants.Add(MediaVariant.Create(
                id, file.Variant, file.Format, file.Width, file.Height, file.Content.Length, path));
        }

        db.AddRange(variants);
        asset.Complete(variants.Sum(v => v.SizeBytes));
        await db.SaveChangesAsync(ct);
        return id;
    }
}
