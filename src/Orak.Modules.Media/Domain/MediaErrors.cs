using Orak.SharedKernel.Results;

namespace Orak.Modules.Media.Domain;

internal static class MediaErrors
{
    public static readonly Error TooLarge = new Error("media.upload.too_large", "Media.Upload.TooLarge");

    public static readonly Error TypeNotAllowed = new Error("media.upload.type_not_allowed", "Media.Upload.TypeNotAllowed");

    public static readonly Error Unreadable = new Error("media.upload.unreadable", "Media.Upload.Unreadable");

    public static readonly Error TooManyPixels = new Error("media.upload.too_many_pixels", "Media.Upload.TooManyPixels");

    public static readonly Error TooManyUploads = new Error("media.upload.too_many", "Media.Upload.TooMany");
}
