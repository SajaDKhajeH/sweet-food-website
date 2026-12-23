using System.Text.RegularExpressions;
using Microsoft.Extensions.Localization;
using Orak.SharedKernel.Text;
using Orak.Web.Common;

namespace Orak.Web.Cms.Help;

/// <summary>
/// The texts of the help name a button by its resource key, so a button that is renamed is renamed here as well.
/// </summary>
internal static partial class HelpText
{
    /// <returns>The resource keys in a text.</returns>
    public static IEnumerable<string> KeysIn(string text) => Key().Matches(text).Select(m => m.Groups["key"].Value);

    /// <returns>The parts of a text in their order, and which of them are the words on a button.</returns>
    public static IEnumerable<(string Text, bool IsName)> Parts(string text, IStringLocalizer<SharedResource> localizer)
    {
        var start = 0;
        foreach (Match match in Key().Matches(text))
        {
            if (match.Index > start)
            {
                yield return (FaDigits.ToPersian(text[start..match.Index]), false);
            }

            yield return (localizer[match.Groups["key"].Value], true);
            start = match.Index + match.Length;
        }

        if (start < text.Length)
        {
            yield return (FaDigits.ToPersian(text[start..]), false);
        }
    }

    [GeneratedRegex(@"\{(?<key>[A-Za-z][A-Za-z0-9.]*)\}")]
    private static partial Regex Key();
}
