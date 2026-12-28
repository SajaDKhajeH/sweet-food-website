using System.Globalization;

namespace Orak.Web.Public;

/// <summary>Draws stars. The first one is the one on the right, as people read.</summary>
internal static class ReviewStars
{
    /// <summary>One star in a square of 24.</summary>
    public const string One = "M12 " + Outline;

    /// <summary>Five of them side by side.</summary>
    public const string Five = One + "M36 " + Outline + "M60 " + Outline + "M84 " + Outline + "M108 " + Outline;

    /// <summary>The width of <see cref="Five"/>.</summary>
    public const int Width = 120;

    private const string Outline = "2.6l2.9 5.9 6.5.95-4.7 4.6 1.1 6.45-5.8-3.05-5.8 3.05 1.1-6.45-4.7-4.6 6.5-.95z";

    /// <summary>How much of <see cref="Five"/> is full.</summary>
    public static decimal WidthOf(decimal rating) => rating * Width / 5;

    /// <summary>A number of a drawing, whatever the language of the page.</summary>
    public static string Number(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
