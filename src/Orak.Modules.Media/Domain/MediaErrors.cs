using Orak.SharedKernel.Results;

namespace Orak.Modules.Media.Domain;

internal static class MediaErrors
{
    public static readonly Error TooLarge = new Error("media.upload.too_large", "Media.Upload.TooLarge");

    public static readonly Error TypeNotAllowed = new Error("media.upload.type_not_allowed", "Media.Upload.TypeNotAllowed");

    public static readonly Error Unreadable = new Error("media.upload.unreadable", "Media.Upload.Unreadable");

    public static readonly Error TooManyPixels = new Error("media.upload.too_many_pixels", "Media.Upload.TooManyPixels");

    public static readonly Error TooManyUploads = new Error("media.upload.too_many", "Media.Upload.TooMany");

    public static readonly Error NotFound = new Error("media.asset.not_found", "Media.Asset.NotFound");

    /// <summary>Something shows the image. What it is, <see cref="Services.IMediaLibrary.GetUsesAsync"/> tells.</summary>
    public static readonly Error InUse = new Error("media.asset.in_use", "Media.Asset.InUse");

    public static readonly Error AltTextTooLong = new Error("media.asset.alt_text_too_long", "Media.Asset.AltTextTooLong");
}
