using System.Globalization;
using System.Text.RegularExpressions;

namespace Orak.Modules.Content.Domain;

/// <summary>A tenant's own colour, the only form in which one reaches a style sheet (DESIGN-SYSTEM.md §2).</summary>
internal static partial class ThemeColor
{
    /// <summary>The value of <c>--color-primary</c> in the <c>orak-base</c> theme.</summary>
    public const string DefaultPrimary = "#1f4e5f";

    private const double MinimumContrast = 4.5;

    public static bool IsValid(string value) => Hex().IsMatch(value);

    /// <summary>
    /// The theme writes the primary colour on white and white on the primary colour, so one check covers both.
    /// </summary>
    public static bool IsReadableWithWhite(string value) => 1.05 / (Luminance(value) + 0.05) >= MinimumContrast;

    // WCAG 2.1, relative luminance.
    private static double Luminance(string value) =>
        (0.2126 * Channel(value, 1)) + (0.7152 * Channel(value, 3)) + (0.0722 * Channel(value, 5));

    private static double Channel(string value, int start)
    {
        var channel = int.Parse(value.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
        return channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
    }

    [GeneratedRegex(@"^#[0-9a-f]{6}\z")]
    private static partial Regex Hex();
}
