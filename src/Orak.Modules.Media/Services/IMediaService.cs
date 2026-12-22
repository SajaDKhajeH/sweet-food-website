using Orak.SharedKernel.Results;

namespace Orak.Modules.Media.Services;

/// <summary>The images of the current tenant.</summary>
public interface IMediaService
{
    /// <summary>
    /// Checks an image, stores it in every size and returns its asset id. The file name is only kept to show it.
    /// </summary>
    Task<Result<Guid>> UploadAsync(string fileName, Stream content, CancellationToken ct);
}
