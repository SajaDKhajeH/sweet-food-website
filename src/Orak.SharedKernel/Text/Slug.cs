using System.Globalization;
using System.Text;

namespace Orak.SharedKernel.Text;

/// <summary>Content slugs (Persian allowed). Tenant slugs are DNS labels and have stricter rules.</summary>
public static class Slug
{
    public const int MaxLength = 200;

    private const char Zwnj = '\u200C';

    /// <returns>The normalized slug, or an empty string when nothing usable remains.</returns>
    public static string Normalize(string? input)
    {
        var builder = new StringBuilder();
        var pendingHyphen = false;
        var pendingZwnj = false;

        foreach (var rune in PersianText.Normalize(input).ToLowerInvariant().EnumerateRunes())
        {
            if (rune.Value == Zwnj)
            {
                pendingZwnj = true;
                continue;
            }

            if (!IsSlugRune(rune))
            {
                pendingHyphen = true;
                continue;
            }

            var separator = builder.Length == 0 ? null
                : pendingHyphen ? "-"
                : pendingZwnj ? Zwnj.ToString()
                : null;

            if (builder.Length + (separator?.Length ?? 0) + rune.Utf16SequenceLength > MaxLength)
            {
                break;
            }

            builder.Append(separator).Append(rune.ToString());
            pendingHyphen = false;
            pendingZwnj = false;
        }

        return builder.ToString();
    }

    private static bool IsSlugRune(Rune rune) =>
        Rune.IsLetterOrDigit(rune) || Rune.GetUnicodeCategory(rune) == UnicodeCategory.NonSpacingMark;
}
