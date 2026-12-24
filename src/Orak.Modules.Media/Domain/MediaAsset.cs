using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Media.Domain;

/// <summary>An uploaded image. Its files never change: replacing an image is a new asset.</summary>
internal sealed class MediaAsset : Entity, ITenantOwned
{
    internal const int FileNameMaxLength = 255;
    internal const int TextMaxLength = 300;

    private MediaAsset()
    {
    }

    public Guid TenantId { get; private set; }

    /// <summary>As the user named it, for display only. No path is made from it.</summary>
    public string OriginalFileName { get; private set; } = string.Empty;

    /// <summary>Of the stored original.</summary>
    public string ContentType { get; private set; } = string.Empty;

    /// <summary>All stored files together: what the asset takes from the storage quota.</summary>
    public long SizeBytes { get; private set; }

    public int Width { get; private set; }

    public int Height { get; private set; }

    public string AltText { get; private set; } = string.Empty;

    public string? Title { get; private set; }

    /// <summary>Of the file as it was uploaded, in lower-case hexadecimal, to notice a second upload of it.</summary>
    public string Sha256 { get; private set; } = string.Empty;

    /// <summary>The stored original.</summary>
    public string StoragePath { get; private set; } = string.Empty;

    public MediaStatus Status { get; private set; }

    public bool IsDeleted { get; private set; }

    /// <summary>
    /// Of one customer, such as a photo of a garment that is being sewn: not in the library, not at the address of the
    /// images, and gone soon after nothing shows it any more (ADR-0027).
    /// </summary>
    public bool IsPrivate { get; private set; }

    public ICollection<MediaVariant> Variants { get; } = [];

    /// <summary>Recorded before the first file is written, so that no file exists without a row to find it by.</summary>
    internal static MediaAsset Start(
        Guid id, string fileName, MediaFormat format, int width, int height, string sha256, string storagePath, bool isPrivate = false) => new()
        {
            Id = id,
            OriginalFileName = CleanFileName(fileName),
            ContentType = format.ContentType(),
            Width = width,
            Height = height,
            Sha256 = sha256,
            StoragePath = storagePath,
            Status = MediaStatus.Processing,
            IsPrivate = isPrivate,
        };

    internal void Complete(long sizeBytes)
    {
        SizeBytes = sizeBytes;
        Status = MediaStatus.Ready;
    }

    internal void Describe(string altText) => AltText = altText;

    /// <summary>The last part of a path from any system, without control characters, cut to fit.</summary>
    internal static string CleanFileName(string fileName)
    {
        var name = fileName[(fileName.LastIndexOfAny(['/', '\\']) + 1)..];
        name = string.Concat(name.Where(c => !char.IsControl(c))).Trim();
        return name.Length <= FileNameMaxLength ? name : name[..FileNameMaxLength];
    }
}
