using System.Text.RegularExpressions;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

/// <summary>Reads the materials out of a composition that the staff typed freely, such as "80% cotton, 20% polyester".</summary>
internal static partial class FabricMaterials
{
    /// <summary>A longer part is a sentence, not the name of a material.</summary>
    private const int MaxLength = 40;

    public static IEnumerable<string> Of(string? composition) =>
        Separators().Split(PersianText.Normalize(composition))
            .Select(part => part.Trim(' ', '\u200C', ':', '-', '.'))
            .Where(part => part.Length <= MaxLength && CatalogFields.IsVisible(part));

    // Numbers, percent signs (also the Persian one, and the word), brackets, commas and the like, and the word "and".
    [GeneratedRegex(
        @"[0-9]+(?:[.\u066B/][0-9]+)?|[%\u066A()\[\],\u060C;\u061B/+&\r\n]|(?<!\S)(?:\u062F\u0631\u0635\u062F|\u0648|and)(?!\S)",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Separators();
}
