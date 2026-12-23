using System.Text.RegularExpressions;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

/// <summary>Reads what a product is for out of the text the staff typed freely, such as "coat, skirt, curtain".</summary>
internal static partial class FabricUsages
{
    /// <summary>A longer part is a sentence, not a use.</summary>
    private const int MaxLength = 30;

    public static IEnumerable<string> Of(string? usage) =>
        Separators().Split(PersianText.Normalize(usage))
            .Select(part => part.Trim(' ', '\u200C', ':', '-', '.'))
            .Where(part => part.Length <= MaxLength && CatalogFields.IsVisible(part));

    // Not the word "and", which stands inside a use as well: "shirts for men and women".
    [GeneratedRegex(@"[,\u060C;\u061B/\r\n]")]
    private static partial Regex Separators();
}
