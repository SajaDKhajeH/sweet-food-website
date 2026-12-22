namespace Orak.SharedKernel.Text;

/// <summary>
/// Texts as a search compares them, so that a word is found however it was typed: with or without a half-space, a space
/// or a hyphen, with alef madda or a plain alef, in capitals or not.
/// </summary>
public static class SearchText
{
    public const int MaxLength = 100;
    private const int MaxWords = 8;

    /// <summary>Left out: space, no-break space, half-space (ZWNJ), tatweel and hyphen.</summary>
    private const string Ignored = " \u00A0\u200C\u0640-";

    /// <summary>
    /// The normal form of <see cref="PersianText"/>, without what is ignored and with one letter for those that are
    /// written in several ways. A query that compares a column has to change it in the same way.
    /// </summary>
    public static string Fold(string? text) => string.Concat(
        PersianText.Normalize(text).Where(c => !Ignored.Contains(c)).Select(c => c switch
        {
            '\u0622' or '\u0623' or '\u0625' => '\u0627', // alef with madda or hamza
            '\u0624' => '\u0648', // waw with hamza
            '\u0626' => '\u06CC', // yeh with hamza
            '\u0629' or '\u06C0' => '\u0647', // teh marbuta, heh with yeh
            _ => char.ToLowerInvariant(c),
        }));

    /// <returns>The folded words of what a visitor typed; empty when there is nothing to search for.</returns>
    public static IReadOnlyList<string> Words(string? typed) =>
    [
        .. PersianText.Normalize(typed).Split([' ', '\t', '\u00A0', '\u200C', '-'], StringSplitOptions.RemoveEmptyEntries)
            .Select(Fold)
            .Where(word => word.Any(char.IsLetterOrDigit))
            .Distinct()
            .Take(MaxWords),
    ];
}
