using Orak.Modules.Media.Domain;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Media.Services;

public static class MediaLibraryLimits
{
    public const int PageSize = 25;

    public const int AltTextMaxLength = MediaAsset.TextMaxLength;

    /// <summary>Whether an upload was only refused because the user has sent too many within a minute.</summary>
    public static bool IsUploadPause(Error error) => error == MediaErrors.TooManyUploads;
}
