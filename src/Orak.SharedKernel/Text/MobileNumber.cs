namespace Orak.SharedKernel.Text;

/// <summary>Iranian mobile numbers, canonical form <c>09xxxxxxxxx</c>.</summary>
public static class MobileNumber
{
    private const int Length = 11;

    public static bool TryNormalize(string? input, out string mobile)
    {
        mobile = string.Empty;

        // Separators and invisible direction marks are commonly pasted along with a number.
        var digits = new string([.. PersianText.ToAsciiDigits(input).Where(c => !IsIgnorable(c))]);

        if (digits.StartsWith("+98", StringComparison.Ordinal))
        {
            digits = "0" + digits[3..];
        }
        else if (digits.StartsWith("0098", StringComparison.Ordinal))
        {
            digits = "0" + digits[4..];
        }
        else if (digits.Length == Length - 1 && digits[0] == '9')
        {
            digits = "0" + digits;
        }

        if (digits.Length != Length
            || !digits.StartsWith("09", StringComparison.Ordinal)
            || !digits.All(char.IsAsciiDigit))
        {
            return false;
        }

        mobile = digits;
        return true;
    }

    private static bool IsIgnorable(char c) =>
        char.IsWhiteSpace(c)
        || c is '-' or '(' or ')'
        || c is >= '\u200B' and <= '\u200F'
        || c is >= '\u202A' and <= '\u202E'
        || c is >= '\u2066' and <= '\u2069';
}
