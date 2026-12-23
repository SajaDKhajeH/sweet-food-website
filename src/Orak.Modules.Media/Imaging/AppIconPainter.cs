using System.Text;
using Orak.Modules.Media.Domain;
using Orak.Modules.Media.Services;
using SkiaSharp;

namespace Orak.Modules.Media.Imaging;

/// <summary>
/// A logo stands on a plate of its own background if it has one, and on white otherwise. The margins it was saved with
/// are left out, so that every logo comes out about as large.
/// </summary>
internal sealed class AppIconPainter(IMediaReader media) : IAppIconPainter
{
    // Of the width of the icon.
    private const float LogoWidth = 0.72f;
    private const float LetterWidth = 0.5f;
    private const float SafeCircle = 0.8f;
    private const float CornerRadius = 0.22f;

    // How far apart two values of a channel are for the same colour, after the compression of the image.
    private const int SameColor = 24;

    // The letters and digits of Vazirmatn Bold, so that a server without Persian fonts draws them too.
    private static readonly Lazy<SKTypeface> Letters = new(() =>
    {
        using var font = typeof(AppIconPainter).Assembly.GetManifestResourceStream("Orak.Modules.Media.Letters.ttf");
        return SKTypeface.FromStream(font) ?? throw new InvalidOperationException("The font of the icons cannot be read.");
    });

    public async Task<byte[]> PaintAsync(AppIconLook look, AppIconShape shape, int size, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(look);
        using var logo = look.LogoId is { } id ? await ReadAsync(id, ct) : null;
        return Paint(look, logo, shape, size);
    }

    /// <param name="logo">Null for the letter.</param>
    internal static byte[] Paint(AppIconLook look, SKBitmap? logo, AppIconShape shape, int size)
    {
        using var surface = SKSurface.Create(new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Premul));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);

        var (plate, content) = logo is null ? (SKColor.Parse(look.Color), SKRectI.Empty) : Measure(logo);
        using (var paint = new SKPaint { Color = plate, IsAntialias = true })
        {
            var radius = shape == AppIconShape.Rounded ? size * CornerRadius : 0;
            canvas.DrawRoundRect(new SKRect(0, 0, size, size), radius, radius, paint);
        }

        if (logo is not null)
        {
            DrawLogo(canvas, logo, content, shape, size);
        }
        else if (look.Letter is { Length: > 0 } letter)
        {
            DrawLetter(canvas, letter, size);
        }

        using var image = surface.Snapshot();
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    private async Task<SKBitmap?> ReadAsync(Guid id, CancellationToken ct)
    {
        if (await media.OpenAsync(id, MediaVariantName.Medium, acceptsWebp: true, ct) is not { } file)
        {
            return null;
        }

        await using var content = file.Content;
        return SKBitmap.Decode(content);
    }

    /// <summary>The colour behind the logo, and the part of the image that is more than background.</summary>
    private static (SKColor Plate, SKRectI Content) Measure(SKBitmap logo)
    {
        var (width, height, pixels) = (logo.Width, logo.Height, logo.Pixels);
        SKColor[] corners = [pixels[0], pixels[width - 1], pixels[^width], pixels[^1]];
        var hasPlate = Array.TrueForAll(corners, c => c.Alpha == byte.MaxValue && IsNear(c, corners[0]));
        var plate = hasPlate && !IsNear(corners[0], SKColors.White) ? corners[0] : SKColors.White;

        var (left, top, right, bottom) = (width, height, 0, 0);
        for (var i = 0; i < pixels.Length; i++)
        {
            if (hasPlate ? IsNear(pixels[i], corners[0]) : pixels[i].Alpha < SameColor)
            {
                continue;
            }

            var (y, x) = Math.DivRem(i, width);
            (left, top) = (Math.Min(left, x), Math.Min(top, y));
            (right, bottom) = (Math.Max(right, x + 1), Math.Max(bottom, y + 1));
        }

        // One colour from end to end.
        return (plate, right > left ? new SKRectI(left, top, right, bottom) : new SKRectI(0, 0, width, height));
    }

    private static bool IsNear(SKColor a, SKColor b) =>
        Math.Abs(a.Red - b.Red) < SameColor && Math.Abs(a.Green - b.Green) < SameColor && Math.Abs(a.Blue - b.Blue) < SameColor;

    private static void DrawLogo(SKCanvas canvas, SKBitmap logo, SKRectI content, AppIconShape shape, int size)
    {
        var scale = shape == AppIconShape.Maskable
            ? size * SafeCircle / MathF.Sqrt(((float)content.Width * content.Width) + ((float)content.Height * content.Height))
            : size * LogoWidth / Math.Max(content.Width, content.Height);
        var (width, height) = (content.Width * scale, content.Height * scale);
        using var image = SKImage.FromBitmap(logo);
        using var paint = new SKPaint { IsAntialias = true };
        canvas.DrawImage(
            image,
            content,
            SKRect.Create((size - width) / 2, (size - height) / 2, width, height),
            new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear),
            paint);
    }

    // Centred by its shape: the line of a letter sits elsewhere for each one.
    private static void DrawLetter(SKCanvas canvas, string letter, int size)
    {
        using var font = new SKFont(Letters.Value, size);
        var glyph = font.GetGlyph(Rune.GetRuneAt(letter, 0).Value);
        using var path = glyph == 0 ? null : font.GetGlyphPath(glyph);
        if (path is null || path.TightBounds is not { Width: > 0, Height: > 0 } bounds)
        {
            return;
        }

        canvas.Translate(size / 2f, size / 2f);
        canvas.Scale(size * LetterWidth / Math.Max(bounds.Width, bounds.Height));
        canvas.Translate(-bounds.MidX, -bounds.MidY);
        using var paint = new SKPaint { Color = SKColors.White, IsAntialias = true };
        canvas.DrawPath(path, paint);
    }
}
