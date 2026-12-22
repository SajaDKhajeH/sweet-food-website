namespace Orak.Modules.Media.Domain;

internal static class MediaFormats
{
    public static string ContentType(this MediaFormat format) => format switch
    {
        MediaFormat.Webp => "image/webp",
        MediaFormat.Jpeg => "image/jpeg",
        MediaFormat.Png => "image/png",
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };

    public static string Extension(this MediaFormat format) => format switch
    {
        MediaFormat.Webp => "webp",
        MediaFormat.Jpeg => "jpg",
        MediaFormat.Png => "png",
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };
}
