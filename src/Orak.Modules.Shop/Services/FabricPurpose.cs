using System.Text.RegularExpressions;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

/// <summary>Whether the text about the use of a fabric, which the staff typed freely, speaks of certain things.</summary>
public static partial class FabricPurpose
{
    /// <summary>From this length on a word also counts with an ending, such as "coat" in "for coats".</summary>
    private const int StemLength = 4;

    /// <param name="usage">Such as "coat, skirt, curtain".</param>
    /// <param name="words">What to look for, separated by anything that is not a letter.</param>
    /// <returns>How many of the words are in it.</returns>
    public static int Count(string? usage, string words)
    {
        var said = Split(usage);
        return Split(words).Count(word => said.Any(s => s == word
            || (word.Length >= StemLength && s.StartsWith(word, StringComparison.Ordinal))));
    }

    private static List<string> Split(string? text) =>
        [.. Separators().Split(PersianText.Normalize(text)).Select(SearchText.Fold).Where(w => w.Length > 0).Distinct()];

    [GeneratedRegex(@"[^\p{L}\p{M}]+")]
    private static partial Regex Separators();
}
