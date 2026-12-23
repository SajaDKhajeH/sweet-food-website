using Orak.Modules.Media.Imaging;
using Orak.Modules.Media.Services;
using SkiaSharp;

namespace Orak.UnitTests;

[Trait("Feature", "F-PWA-02")]
public sealed class AppIconPainterTests
{
    private const int Size = 512;

    // Persian pe and alef: a wide letter with dots below, and a mere stroke.
    private const string Wide = "\u067E";
    private const string Narrow = "\u0627";

    private static readonly SKColor Teal = new(0x1F, 0x4E, 0x5F);

    [Theory]
    [InlineData(AppIconShape.Rounded, 0)]
    [InlineData(AppIconShape.Square, 255)]
    [InlineData(AppIconShape.Maskable, 255)]
    public void Paint_EveryShape_FillsTheSquareAndOnlyTheRoundedOneHasEmptyCorners(AppIconShape shape, byte cornerAlpha)
    {
        using var icon = Paint(null, shape, Wide);

        (icon.Width, icon.Height).ShouldBe((Size, Size));
        icon.GetPixel(0, 0).Alpha.ShouldBe(cornerAlpha);
        icon.GetPixel(Size - 1, Size - 1).Alpha.ShouldBe(cornerAlpha);
        icon.GetPixel(Size / 2, 4).ShouldBe(Teal);
    }

    [Theory]
    [InlineData(Wide)]
    [InlineData(Narrow)]
    [InlineData("S")]
    [InlineData("\u06F7")]
    public void Paint_ALetter_StandsInTheMiddleInsideTheCircleThatEveryPhoneKeeps(string letter)
    {
        using var icon = Paint(null, AppIconShape.Maskable, letter);

        var drawn = Drawn(icon, Teal);
        Math.Max(drawn.Width, drawn.Height).ShouldBeInRange((Size / 2) - 2, (Size / 2) + 2);
        drawn.MidX.ShouldBeInRange((Size / 2) - 2, (Size / 2) + 2);
        drawn.MidY.ShouldBeInRange((Size / 2) - 2, (Size / 2) + 2);
        Farthest(icon, Teal).ShouldBeLessThan(Size * 0.4);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("\u4E16")]
    [InlineData("\U0001F600")]
    public void Paint_WithoutAKnownLetter_IsTheColourAlone(string? letter)
    {
        using var icon = Paint(null, AppIconShape.Square, letter);

        icon.Pixels.ShouldAllBe(p => p == Teal);
    }

    [Theory]
    [InlineData(AppIconShape.Square)]
    [InlineData(AppIconShape.Maskable)]
    public void Paint_ATransparentLogo_StandsOnWhiteWithoutItsMargins(AppIconShape shape)
    {
        // A small mark in the corner of a large empty picture.
        using var logo = Logo(400, 300, SKColors.Transparent, new SKRectI(10, 20, 90, 100));

        using var icon = Paint(logo, shape, Wide);

        icon.GetPixel(0, 0).ShouldBe(SKColors.White);
        icon.GetPixel(Size / 2, Size / 2).ShouldBe(SKColors.Red);
        var drawn = Drawn(icon, SKColors.White);
        drawn.MidX.ShouldBeInRange((Size / 2) - 2, (Size / 2) + 2);
        drawn.Width.ShouldBeGreaterThan(Size / 2);
        if (shape == AppIconShape.Maskable)
        {
            Farthest(icon, SKColors.White).ShouldBeLessThan((Size * 0.4) + 2);
        }
    }

    [Fact]
    public void Paint_ALogoOnItsOwnColour_KeepsThatColourToTheEdge()
    {
        using var logo = Logo(300, 300, SKColors.Navy, new SKRectI(100, 100, 200, 200));

        using var icon = Paint(logo, AppIconShape.Maskable, Wide);

        icon.GetPixel(0, 0).ShouldBe(SKColors.Navy);
        icon.GetPixel(Size / 2, 20).ShouldBe(SKColors.Navy);
        icon.GetPixel(Size / 2, Size / 2).ShouldBe(SKColors.Red);
    }

    [Fact]
    public void Paint_ALogoOfOneColour_IsStillDrawn()
    {
        using var logo = Logo(40, 40, SKColors.Navy, SKRectI.Empty);

        using var icon = Paint(logo, AppIconShape.Square, Wide);

        icon.Pixels.ShouldAllBe(p => p == SKColors.Navy);
    }

    private static SKBitmap Paint(SKBitmap? logo, AppIconShape shape, string? letter) =>
        SKBitmap.Decode(AppIconPainter.Paint(new AppIconLook("#1f4e5f", letter, null), logo, shape, Size));

    private static SKBitmap Logo(int width, int height, SKColor back, SKRectI mark)
    {
        var logo = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(logo);
        canvas.Clear(back);
        using var paint = new SKPaint { Color = SKColors.Red };
        canvas.DrawRect(mark, paint);
        return logo;
    }

    /// <summary>The part of the icon that is not its plate.</summary>
    private static SKRectI Drawn(SKBitmap icon, SKColor plate)
    {
        var (xs, ys) = (new List<int>(), new List<int>());
        foreach (var (x, y) in Others(icon, plate))
        {
            xs.Add(x);
            ys.Add(y);
        }

        return new SKRectI(xs.Min(), ys.Min(), xs.Max() + 1, ys.Max() + 1);
    }

    private static double Farthest(SKBitmap icon, SKColor plate) =>
        Others(icon, plate).Max(p => Math.Sqrt(Math.Pow(p.X - (Size / 2), 2) + Math.Pow(p.Y - (Size / 2), 2)));

    private static IEnumerable<(int X, int Y)> Others(SKBitmap icon, SKColor plate) =>
        icon.Pixels.Select((p, i) => (p, i)).Where(p => p.p != plate).Select(p => (p.i % Size, p.i / Size));
}
