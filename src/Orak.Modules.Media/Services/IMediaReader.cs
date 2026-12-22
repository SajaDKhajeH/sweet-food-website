namespace Orak.Modules.Media.Services;

/// <summary>The images of the current tenant that may be shown: finished and not deleted.</summary>
public interface IMediaReader
{
    /// <returns>What was found, by id. An id of another tenant is not found.</returns>
    Task<IReadOnlyDictionary<Guid, MediaImage>> FindAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);

    /// <summary>
    /// One size of an image, in WebP if there is one and the reader takes it. Null when there is nothing to show.
    /// The caller disposes the content.
    /// </summary>
    Task<MediaFile?> OpenAsync(Guid id, string variant, bool acceptsWebp, CancellationToken ct);
}
