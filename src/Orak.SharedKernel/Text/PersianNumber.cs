using System.Globalization;
using System.Text.RegularExpressions;

namespace Orak.SharedKernel.Text;

/// <summary>Numbers as people type and read them in Persian. Storage and URLs use the invariant form.</summary>
public static partial class PersianNumber
{
    private const char DecimalSeparator = '\u066B';
    private const char GroupSeparator = '\u066C';

    /// <summary>
    /// Reads a number that is not negative: Persian, Arabic or ASCII digits, a decimal point or its Persian form, and
    /// separators between groups of three digits. "1,5" is refused, because it could mean 1.5 or 15.
    /// </summary>
    public static bool TryParse(string? input, out decimal value)
    {
        value = 0;
        var text = PersianText.Normalize(input).Replace(DecimalSeparator, '.').Replace(GroupSeparator, ',');
        return Pattern().IsMatch(text)
            && decimal.TryParse(
                text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out value);
    }

    /// <returns>Persian digits in groups of three, without zeros at the end of the fraction.</returns>
    public static string Format(decimal value) =>
        FaDigits.ToPersian(value.ToString("#,##0.############", CultureInfo.InvariantCulture))
            .Replace(',', GroupSeparator)
            .Replace('.', DecimalSeparator);

    [GeneratedRegex(@"\A(?:[0-9]{1,3}(?:,[0-9]{3})+|[0-9]{1,20})(?:\.[0-9]{1,8})?\z", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
