using Orak.Modules.Media.Domain;

namespace Orak.Modules.Media.Services;

/// <summary>One size of an image in one format.</summary>
internal sealed record StoredFile(Guid Id, MediaFormat Format, string StoragePath)
{
    /// <returns>The best one for a reader. The other format comes second either way: a WebP upload has no other.</returns>
    public static StoredFile? Choose(IEnumerable<StoredFile> files, bool acceptsWebp) =>
        files.OrderByDescending(f => f.Format == MediaFormat.Webp == acceptsWebp).FirstOrDefault();
}
