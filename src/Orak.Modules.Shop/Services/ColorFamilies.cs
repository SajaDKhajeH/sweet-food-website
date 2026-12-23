using System.Globalization;

namespace Orak.Modules.Shop.Services;

/// <summary>Finds the family of a colour from its code. Names say too little: every shop has its own.</summary>
internal static class ColorFamilies
{
    /// <param name="hex">As "#rrggbb"; anything else has no family.</param>
    public static ColorFamily? Of(string? hex)
    {
        if (hex is not ['#', _, _, _, _, _, _]
            || !int.TryParse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb))
        {
            return null;
        }

        var (red, green, blue) = ((rgb >> 16) / 255.0, ((rgb >> 8) & 255) / 255.0, (rgb & 255) / 255.0);
        var (max, min) = (Math.Max(red, Math.Max(green, blue)), Math.Min(red, Math.Min(green, blue)));
        var (strength, light) = (max - min, (max + min) / 2);

        // Without much colour in it.
        if (strength < 0.06 || (strength < 0.07 && light > 0.9))
        {
            return max < 0.2 ? ColorFamily.Black : light > 0.9 ? ColorFamily.White : ColorFamily.Grey;
        }

        // The place on the circle of colours, from red at 0 over green at 120 and blue at 240 back to red.
        var hue = 60 * (max == red ? ((green - blue) / strength) + 6
            : max == green ? ((blue - red) / strength) + 2
            : ((red - green) / strength) + 4) % 360;
        return hue switch
        {
            < 15 or >= 340 => light > 0.65 ? ColorFamily.Pink : ColorFamily.Red,
            < 50 when light > 0.6 && strength < 0.4 => ColorFamily.Beige,
            >= 36 and < 50 when strength > 0.45 => ColorFamily.Yellow,
            < 50 => strength > 0.5 ? ColorFamily.Orange : ColorFamily.Brown,
            < 65 when light > 0.45 && strength > 0.35 => ColorFamily.Yellow,
            < 172 => ColorFamily.Green,
            < 255 => ColorFamily.Blue,
            >= 330 when light < 0.35 => ColorFamily.Red,
            >= 310 when light > 0.4 => ColorFamily.Pink,
            _ => ColorFamily.Purple,
        };
    }
}
