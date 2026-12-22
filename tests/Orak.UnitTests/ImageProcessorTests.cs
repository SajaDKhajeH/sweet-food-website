using System.Buffers.Binary;
using System.Text;
using Orak.Modules.Media.Domain;
using Orak.Modules.Media.Imaging;
using Orak.SharedKernel.Results;
using SkiaSharp;

namespace Orak.UnitTests;

[Trait("Feature", "F-MED-02")]
public sealed class ImageProcessorTests : IDisposable
{
    private const string Secret = "GPS 35.6892N 51.3890E";

    private readonly ImageProcessor _processor = new();

    public void Dispose() => _processor.Dispose();

    [Fact]
    public async Task Process_LargeJpeg_GivesEverySizeInWebpAndJpeg()
    {
        var image = (await ProcessAsync(Picture(2000, 1000, SKEncodedImageFormat.Jpeg))).Value;

        (image.Format, image.Width, image.Height).ShouldBe((MediaFormat.Jpeg, 2000, 1000));
        image.Files.Select(f => (f.Variant, f.Format, f.Width, f.Height)).ShouldBe(
            [
                ("original", MediaFormat.Jpeg, 2000, 1000),
                ("lg", MediaFormat.Webp, 1600, 800),
                ("lg", MediaFormat.Jpeg, 1600, 800),
                ("md", MediaFormat.Webp, 800, 400),
                ("md", MediaFormat.Jpeg, 800, 400),
                ("thumb", MediaFormat.Webp, 320, 160),
                ("thumb", MediaFormat.Jpeg, 320, 160),
            ],
            ignoreOrder: true);
        foreach (var file in image.Files)
        {
            using var codec = SKCodec.Create(new MemoryStream(file.Content));
            (codec.EncodedFormat.ToString(), codec.Info.Width, codec.Info.Height)
                .ShouldBe((file.Format.ToString(), file.Width, file.Height));
        }
    }

    [Fact]
    public async Task Process_Webp_NeedsNoSecondFormat()
    {
        var image = (await ProcessAsync(Picture(900, 900, SKEncodedImageFormat.Webp))).Value;

        image.Files.Select(f => f.Format).Distinct().ShouldBe([MediaFormat.Webp]);
        image.Files.Select(f => f.Variant).ShouldBe(["original", "lg", "md", "thumb"]);
    }

    [Fact]
    public async Task Process_SmallImage_IsNeverEnlarged()
    {
        var image = (await ProcessAsync(Picture(100, 40, SKEncodedImageFormat.Png))).Value;

        image.Files.Count.ShouldBe(7);
        image.Files.ShouldAllBe(f => f.Width == 100 && f.Height == 40);
    }

    [Fact]
    public async Task Process_VeryFlatImage_KeepsAtLeastOnePixelOfHeight()
    {
        var image = (await ProcessAsync(Picture(4000, 2, SKEncodedImageFormat.Png))).Value;

        image.Files.Where(f => f.Variant == "thumb").ShouldAllBe(f => f.Width == 320 && f.Height == 1);
    }

    [Fact]
    public async Task Process_TransparentPng_StaysTransparent()
    {
        using var bitmap = new SKBitmap(new SKImageInfo(400, 400, SKColorType.Rgba8888, SKAlphaType.Premul));
        bitmap.Erase(SKColors.Transparent);

        var image = (await ProcessAsync(Encode(bitmap, SKEncodedImageFormat.Png))).Value;

        foreach (var file in image.Files)
        {
            using var stored = SKBitmap.Decode(file.Content);
            stored.GetPixel(stored.Width / 2, stored.Height / 2).Alpha.ShouldBe((byte)0);
        }
    }

    // Top left red, top right green, bottom left blue, bottom right white: where each corner is shown for every
    // value of the EXIF orientation.
    [Theory]
    [InlineData(1, "RGBW")]
    [InlineData(2, "GRWB")]
    [InlineData(3, "WBGR")]
    [InlineData(4, "BWRG")]
    [InlineData(5, "RBGW")]
    [InlineData(6, "BRWG")]
    [InlineData(7, "WGBR")]
    [InlineData(8, "GWRB")]
    public async Task Process_PhotoTakenWithTurnedCamera_IsStoredUpright(int orientation, string corners)
    {
        var upload = WithExif(Picture(400, 200, SKEncodedImageFormat.Jpeg), orientation);

        var image = (await ProcessAsync(upload)).Value;

        (image.Width, image.Height).ShouldBe(orientation >= 5 ? (200, 400) : (400, 200));
        foreach (var file in image.Files)
        {
            using var stored = SKBitmap.Decode(file.Content);
            Corners(stored).ShouldBe(corners, $"{file.Variant} {file.Format}");
        }
    }

    [Fact]
    public async Task Process_ImageWithMetadata_StoresNoneOfIt()
    {
        var upload = WithExif(Picture(400, 200, SKEncodedImageFormat.Jpeg), 1);
        Contains(upload, Secret).ShouldBeTrue();

        var image = (await ProcessAsync(upload)).Value;

        image.Files.ShouldAllBe(f => !Contains(f.Content, Secret) && !Contains(f.Content, "Exif"));
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Webp)]
    public async Task Process_PolyglotWithPayloadAfterTheImage_LeavesThePayloadBehind(SKEncodedImageFormat format)
    {
        byte[] upload = [.. Picture(400, 200, format), .. "<script>alert(1)</script>"u8];

        var image = (await ProcessAsync(upload)).Value;

        image.Files.ShouldAllBe(f => !Contains(f.Content, "<script>"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("GIF89a/*<svg/onload=alert(1)>*/")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"/>")]
    [InlineData("<html><script>alert(1)</script></html>")]
    [InlineData("%PDF-1.7")]
    [InlineData("RIFF0000WAVEfmt ")]
    public async Task Process_AnotherType_IsRefused(string content) =>
        (await ProcessAsync(Encoding.ASCII.GetBytes(content))).Error.ShouldBe(MediaErrors.TypeNotAllowed);

    [Fact]
    public async Task Process_SignatureOfAnImageOnScript_IsRefused()
    {
        byte[][] signatures =
        [
            [0xFF, 0xD8, 0xFF, 0xE0],
            [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A],
            [.. "RIFF"u8, 0, 0, 0, 0, .. "WEBP"u8],
        ];
        foreach (var signature in signatures)
        {
            byte[] upload = [.. signature, .. "<script>alert(1)</script>"u8];
            (await ProcessAsync(upload)).Error.ShouldBe(MediaErrors.Unreadable);
        }
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Webp)]
    public async Task Process_CutOffImage_IsRefused(SKEncodedImageFormat format)
    {
        var whole = Picture(400, 200, format);

        (await ProcessAsync(whole[..(whole.Length / 2)])).Error.ShouldBe(MediaErrors.Unreadable);
    }

    [Theory]
    [InlineData(ImageProcessor.MaxSide + 1, 1)]
    [InlineData(1, ImageProcessor.MaxSide + 1)]
    public async Task Process_SideOverTheLimit_IsRefused(int width, int height) =>
        (await ProcessAsync(Picture(width, height, SKEncodedImageFormat.Png))).Error.ShouldBe(MediaErrors.TooManyPixels);

    [Theory]
    [InlineData(60000, 60000)]
    [InlineData(8001, 8000)]
    public async Task Process_DecompressionBomb_IsRefusedFromItsHeader(int width, int height)
    {
        // A real PNG whose header is rewritten to claim another size, with a valid checksum.
        var bomb = Picture(10, 10, SKEncodedImageFormat.Png);
        BinaryPrimitives.WriteInt32BigEndian(bomb.AsSpan(16), width);
        BinaryPrimitives.WriteInt32BigEndian(bomb.AsSpan(20), height);
        BinaryPrimitives.WriteUInt32BigEndian(bomb.AsSpan(29), Crc32(bomb.AsSpan(12, 17)));

        (await ProcessAsync(bomb)).Error.ShouldBe(MediaErrors.TooManyPixels);
    }

    [Fact]
    public async Task Process_WiderThan8000ButFewPixels_IsAccepted() =>
        (await ProcessAsync(Picture(8160, 100, SKEncodedImageFormat.Jpeg))).IsSuccess.ShouldBeTrue();

    private Task<Result<ProcessedImage>> ProcessAsync(byte[] upload) =>
        _processor.ProcessAsync(upload, TestContext.Current.CancellationToken);

    private static byte[] Picture(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        Fill(SKColors.Red, 0, 0);
        Fill(SKColors.Lime, width / 2f, 0);
        Fill(SKColors.Blue, 0, height / 2f);
        canvas.Flush();
        return Encode(bitmap, format);

        void Fill(SKColor color, float x, float y)
        {
            using var paint = new SKPaint { Color = color };
            canvas.DrawRect(x, y, width / 2f, height / 2f, paint);
        }
    }

    private static byte[] Encode(SKBitmap bitmap, SKEncodedImageFormat format)
    {
        using var data = bitmap.Encode(format, 90);
        return data.ToArray();
    }

    private static string Corners(SKBitmap image)
    {
        var (w, h) = (image.Width, image.Height);
        return string.Concat(
            Name(w / 4, h / 4), Name(3 * w / 4, h / 4), Name(w / 4, 3 * h / 4), Name(3 * w / 4, 3 * h / 4));

        char Name(int x, int y)
        {
            var c = image.GetPixel(x, y);
            return (c.Red > 128, c.Green > 128, c.Blue > 128) switch
            {
                (true, false, false) => 'R',
                (false, true, false) => 'G',
                (false, false, true) => 'B',
                (true, true, true) => 'W',
                _ => '?',
            };
        }
    }

    /// <summary>Puts an EXIF block with an orientation and a readable text right after the start of a JPEG.</summary>
    private static byte[] WithExif(byte[] jpeg, int orientation)
    {
        var text = Encoding.ASCII.GetBytes(Secret + "\0");
        byte[] tiff =
        [
            .. "MM\0*"u8, 0, 0, 0, 8,
            0, 2,
            0x01, 0x0E, 0, 2, 0, 0, 0, (byte)text.Length, 0, 0, 0, 38,
            0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, (byte)orientation, 0, 0,
            0, 0, 0, 0,
            .. text,
        ];
        byte[] body = [.. "Exif\0\0"u8, .. tiff];
        var length = body.Length + 2;
        return [.. jpeg[..2], 0xFF, 0xE1, (byte)(length >> 8), (byte)length, .. body, .. jpeg[2..]];
    }

    private static bool Contains(byte[] content, string text) =>
        content.AsSpan().IndexOf(Encoding.ASCII.GetBytes(text)) >= 0;

    private static uint Crc32(ReadOnlySpan<byte> bytes)
    {
        var crc = uint.MaxValue;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) == 1 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
            }
        }

        return ~crc;
    }
}
