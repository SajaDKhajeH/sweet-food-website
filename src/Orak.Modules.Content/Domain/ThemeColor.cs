using System.Globalization;
using System.Text.RegularExpressions;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Content.Domain;

/// <summary>A tenant's own colour, the only form in which one reaches a style sheet (DESIGN-SYSTEM.md §2).</summary>
internal static partial class ThemeColor
{
    /// <summary>The value of <c>--color-primary</c> in the <c>orak-base</c> theme.</summary>
    public const string DefaultPrimary = "#1f4e5f";

    /// <summary>The value of <c>--color-primary</c> in <c>studio.css</c>, the look of a studio over that theme.</summary>
    public const string StudioPrimary = "#87581a";

    /// <summary>The value of <c>--color-surface</c> in the dark colours of that theme, the lightest that stands behind text.</summary>
    public const string DarkSurface = "#212427";

    private const double MinimumContrast = 4.5;

    /// <summary>The main colour of a site whose owner has not chosen one.</summary>
    public static string DefaultFor(Vertical? vertical) => vertical == Vertical.Studio ? StudioPrimary : DefaultPrimary;

    public static bool IsValid(string value) => Hex().IsMatch(value);

    /// <summary>
    /// The theme writes the primary colour on white and white on the primary colour, so one check covers both.
    /// </summary>
    public static bool IsReadableWithWhite(string value) => Contrast(value, "#ffffff") >= MinimumContrast;

    /// <summary>The same hue and saturation, as much lighter as it takes to be read on the dark colours.</summary>
    public static string ForDark(string value)
    {
        double[] channels = [Channel(value, 1), Channel(value, 3), Channel(value, 5)];
        var lightness = (channels.Max() + channels.Min()) / 2;
        var spread = 1 - Math.Abs((2 * lightness) - 1);
        var shown = value;
        for (var next = lightness; Contrast(shown, DarkSurface) < MinimumContrast; next += 0.01)
        {
            // Black and white have no hue to keep.
            var scale = spread == 0 ? 0 : (1 - Math.Abs((2 * next) - 1)) / spread;
            shown = "#" + string.Concat(channels.Select(
                c => ((int)Math.Round(Math.Clamp(next + ((c - lightness) * scale), 0, 1) * 255)).ToString("x2", CultureInfo.InvariantCulture)));
        }

        return shown;
    }

    // WCAG 2.1, contrast ratio.
    private static double Contrast(string one, string other)
    {
        var (a, b) = (Luminance(one), Luminance(other));
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    // WCAG 2.1, relative luminance.
    private static double Luminance(string value) =>
        (0.2126 * Linear(Channel(value, 1))) + (0.7152 * Linear(Channel(value, 3))) + (0.0722 * Linear(Channel(value, 5)));

    private static double Linear(double channel) =>
        channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);

    private static double Channel(string value, int start) =>
        int.Parse(value.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;

    [GeneratedRegex(@"^#[0-9a-f]{6}\z")]
    private static partial Regex Hex();
}
