using Orak.SharedKernel.Results;

namespace Orak.Modules.Media.Services;

/// <summary>
/// Images of the current tenant that belong to one customer (ADR-0027). They are neither in the library nor at
/// <c>/media</c>. Whoever reads them here has to know who may see them: only the upload asks for a permission.
/// </summary>
public interface IPrivateImages
{
    /// <summary>
    /// As <see cref="IMediaService.UploadAsync"/>. One that no owner is reported for (<see cref="IMediaUsageWriter"/>) is
    /// removed about a day later (<see cref="MediaCleanup"/>).
    /// </summary>
    Task<Result<Guid>> UploadAsync(string fileName, Stream content, CancellationToken ct);

    /// <summary>One size of an image, as <see cref="IMediaReader.OpenAsync"/>. The caller disposes the content.</summary>
    Task<MediaFile?> OpenAsync(Guid id, string variant, bool acceptsWebp, CancellationToken ct);
}
