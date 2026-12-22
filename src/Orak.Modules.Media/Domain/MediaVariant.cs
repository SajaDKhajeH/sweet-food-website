using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Media.Domain;

/// <summary>One stored file of an asset: a size in a format.</summary>
internal sealed class MediaVariant : Entity, ITenantOwned
{
    internal const int NameMaxLength = 32;
    internal const int StoragePathMaxLength = 100;

    private MediaVariant()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid MediaAssetId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public MediaFormat Format { get; private set; }

    public int Width { get; private set; }

    public int Height { get; private set; }

    public long SizeBytes { get; private set; }

    public string StoragePath { get; private set; } = string.Empty;

    internal static MediaVariant Create(
        Guid assetId, string name, MediaFormat format, int width, int height, long sizeBytes, string storagePath) => new()
        {
            MediaAssetId = assetId,
            Name = name,
            Format = format,
            Width = width,
            Height = height,
            SizeBytes = sizeBytes,
            StoragePath = storagePath,
        };
}
