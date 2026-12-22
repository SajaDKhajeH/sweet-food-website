using Orak.Modules.Media.Domain;
using Orak.SharedKernel.Results;
using SkiaSharp;

namespace Orak.Modules.Media.Imaging;

/// <summary>
/// Turns an untrusted upload into the files to store (ADR-0009, ADR-0016). Only pixels cross over: every file is
/// encoded anew, so metadata (EXIF, GPS) and anything hidden in or after the image are left behind.
/// </summary>
internal sealed class ImageProcessor : IDisposable
{
    /// <summary>As many as 8000 x 8000, counted together because a 50 megapixel phone goes past 8000 on one side.</summary>
    public const int MaxPixels = 64_000_000;

    /// <summary>What WebP can hold.</summary>
    public const int MaxSide = 16_383;

    private const int OriginalQuality = 90;
    private const int VariantQuality = 80;

    // An image of the greatest size takes 256 MB while it is open, twice that when it has to be turned.
    private readonly SemaphoreSlim _slots = new(2);

    public async Task<Result<ProcessedImage>> ProcessAsync(byte[] upload, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(upload);
        if (Sniff(upload) is not { } format)
        {
            return Result.Failure<ProcessedImage>(MediaErrors.TypeNotAllowed);
        }

        await _slots.WaitAsync(ct);
        try
        {
            return await Task.Run(() => Process(upload, format, ct), ct);
        }
        finally
        {
            _slots.Release();
        }
    }

    public void Dispose() => _slots.Dispose();

    /// <summary>By content. What the browser or the file name says is not asked.</summary>
    private static MediaFormat? Sniff(ReadOnlySpan<byte> bytes) => bytes switch
    {
        [0xFF, 0xD8, 0xFF, ..] => MediaFormat.Jpeg,
        [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, ..] => MediaFormat.Png,
        [(byte)'R', (byte)'I', (byte)'F', (byte)'F', _, _, _, _, (byte)'W', (byte)'E', (byte)'B', (byte)'P', ..] => MediaFormat.Webp,
        _ => null,
    };

    private static Result<ProcessedImage> Process(byte[] upload, MediaFormat format, CancellationToken ct)
    {
        using var data = SKData.CreateCopy(upload);
        using var codec = SKCodec.Create(data);
        if (codec is null || codec.EncodedFormat != ToSkia(format))
        {
            return Result.Failure<ProcessedImage>(MediaErrors.Unreadable);
        }

        // Read from the header, before any memory is taken for the pixels.
        if (codec.Info.Width > MaxSide || codec.Info.Height > MaxSide
            || (long)codec.Info.Width * codec.Info.Height > MaxPixels)
        {
            return Result.Failure<ProcessedImage>(MediaErrors.TooManyPixels);
        }

        var image = Decode(codec);
        if (image is null)
        {
            return Result.Failure<ProcessedImage>(MediaErrors.Unreadable);
        }

        try
        {
            var (width, height) = (image.Width, image.Height);
            var files = new List<ImageFile> { Encode(image, MediaVariantName.Original, format, OriginalQuality) };

            // Each size is made from the one before it, which is quicker and as sharp.
            foreach (var (name, maxWidth) in MediaVariantName.Resized)
            {
                ct.ThrowIfCancellationRequested();
                image = ShrinkTo(image, maxWidth);
                files.Add(Encode(image, name, MediaFormat.Webp, VariantQuality));
                if (format != MediaFormat.Webp)
                {
                    files.Add(Encode(image, name, format, VariantQuality));
                }
            }

            return Result.Success(new ProcessedImage(format, width, height, files));
        }
        finally
        {
            image.Dispose();
        }
    }

    private static SKBitmap? Decode(SKCodec codec)
    {
        // In sRGB, because the colour profile is metadata that does not survive.
        using var srgb = SKColorSpace.CreateSrgb();
        var info = new SKImageInfo(
            codec.Info.Width,
            codec.Info.Height,
            SKColorType.Rgba8888,
            codec.Info.IsOpaque ? SKAlphaType.Opaque : SKAlphaType.Premul,
            srgb);

        var bitmap = new SKBitmap(info);
        if (codec.GetPixels(info, bitmap.GetPixels()) != SKCodecResult.Success)
        {
            bitmap.Dispose();
            return null;
        }

        if (codec.EncodedOrigin == SKEncodedOrigin.TopLeft)
        {
            return bitmap;
        }

        using (bitmap)
        {
            return Turn(bitmap, codec.EncodedOrigin);
        }
    }

    /// <summary>Phones store a picture as the sensor saw it and only note how to hold it.</summary>
    private static SKBitmap Turn(SKBitmap source, SKEncodedOrigin origin)
    {
        var (w, h) = (source.Width, source.Height);
        var turned = new SKBitmap(origin >= SKEncodedOrigin.LeftTop
            ? source.Info.WithSize(h, w)
            : source.Info);

        // x' = a*x + b*y + c and y' = d*x + e*y + f
        var matrix = origin switch
        {
            SKEncodedOrigin.TopRight => Matrix(-1, 0, w, 0, 1, 0),
            SKEncodedOrigin.BottomRight => Matrix(-1, 0, w, 0, -1, h),
            SKEncodedOrigin.BottomLeft => Matrix(1, 0, 0, 0, -1, h),
            SKEncodedOrigin.LeftTop => Matrix(0, 1, 0, 1, 0, 0),
            SKEncodedOrigin.RightTop => Matrix(0, -1, h, 1, 0, 0),
            SKEncodedOrigin.RightBottom => Matrix(0, -1, h, -1, 0, w),
            SKEncodedOrigin.LeftBottom => Matrix(0, 1, 0, -1, 0, w),
            _ => SKMatrix.Identity,
        };

        using var canvas = new SKCanvas(turned);
        canvas.Clear(SKColors.Transparent);
        canvas.SetMatrix(matrix);
        canvas.DrawBitmap(source, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));
        return turned;

        static SKMatrix Matrix(float a, float b, float c, float d, float e, float f) => new(a, b, c, d, e, f, 0, 0, 1);
    }

    /// <summary>Gives back the image itself when it fits, and otherwise disposes it.</summary>
    private static SKBitmap ShrinkTo(SKBitmap image, int maxWidth)
    {
        if (image.Width <= maxWidth)
        {
            return image;
        }

        var height = Math.Max(1, (int)Math.Round(image.Height * (double)maxWidth / image.Width));
        using (image)
        {
            return image.Resize(
                    image.Info.WithSize(maxWidth, height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear))
                ?? throw new InvalidOperationException("The image could not be resized.");
        }
    }

    private static ImageFile Encode(SKBitmap image, string variant, MediaFormat format, int quality)
    {
        using var data = image.Encode(ToSkia(format), quality)
            ?? throw new InvalidOperationException("The image could not be encoded.");
        return new ImageFile(variant, format, image.Width, image.Height, data.ToArray());
    }

    private static SKEncodedImageFormat ToSkia(MediaFormat format) => format switch
    {
        MediaFormat.Webp => SKEncodedImageFormat.Webp,
        MediaFormat.Jpeg => SKEncodedImageFormat.Jpeg,
        MediaFormat.Png => SKEncodedImageFormat.Png,
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };
}
