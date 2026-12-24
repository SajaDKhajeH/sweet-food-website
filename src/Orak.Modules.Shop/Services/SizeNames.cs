using System.Globalization;
using System.Text.RegularExpressions;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

/// <summary>The names of the sizes of a shop for clothing, as they are stored.</summary>
public static partial class SizeNames
{
    public const int MaxLength = 20;

    /// <summary>Stands for "sewn to the measures of the buyer" in place of a size; nobody can type it as one.</summary>
    public const string MadeToMeasure = "*";

    /// <summary>The usual series, to begin with.</summary>
    public static IReadOnlyList<IReadOnlyList<string>> Series { get; } =
    [
        ["36", "38", "40", "42", "44", "46", "48", "50"],
        ["S", "M", "L", "XL", "2XL", "3XL"],
        ["1", "2", "3"],
    ];

    /// <summary>The same size is written in one way.</summary>
    /// <returns>As it is stored; empty when nothing remains.</returns>
    public static string Normalize(string? typed) => PersianText.Normalize(typed).ToUpperInvariant();

    /// <summary>Reads several sizes at once, as people write them: with commas, spaces or both.</summary>
    /// <returns>Normalized. A space stays where it may be a part of a name.</returns>
    public static IReadOnlyList<string> Split(string? typed) =>
    [
        .. (typed ?? string.Empty).Split([',', '\u060c', '\n']).SelectMany(part =>
        {
            var words = Normalize(part).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            return words.All(w => char.IsAsciiLetterOrDigit(w[0])) ? words : [string.Join(' ', words)];
        }),
    ];

    /// <param name="name">Normalized.</param>
    internal static bool IsValid(string name) => name.Length <= MaxLength && CatalogFields.IsVisible(name);

    /// <returns>From the smallest to the largest; other words after them, sewing to measure last.</returns>
    public static IReadOnlyList<string> Sort(IEnumerable<string> names) =>
        [.. names.OrderBy(Rank).ThenBy(n => n, StringComparer.CurrentCulture)];

    /// <returns>As <see cref="Sort"/>, but words stay in the order they were in: only the shop knows which is the larger one.</returns>
    internal static IEnumerable<SizeChartRow> InSequence(IEnumerable<SizeChartRow> rows) => rows.OrderBy(r => Rank(r.Size));

    private static (int Group, decimal Place) Rank(string name)
    {
        if (name == MadeToMeasure)
        {
            return (3, 0);
        }

        if (decimal.TryParse(Number().Match(name).Value, CultureInfo.InvariantCulture, out var number))
        {
            return (0, number);
        }

        if (Letter().Match(name) is not { Success: true } match)
        {
            return (2, 0);
        }

        // How many X there are, whether written out or as a number before it.
        var x = int.TryParse(match.Groups["count"].Value, CultureInfo.InvariantCulture, out var typed) ? typed : match.Groups["x"].Length;
        return (1, match.Groups["end"].Value.ToUpperInvariant() switch
        {
            "S" => 1 - x,
            "L" => 3 + x,
            _ => 2,
        });
    }

    /// <summary>The beginning of 38, 38-40 and 38/40, but not of 2XL.</summary>
    [GeneratedRegex(@"\A\d+(?=\z|[^0-9A-Za-z])", RegexOptions.CultureInvariant)]
    private static partial Regex Number();

    [GeneratedRegex(@"\A(?<count>\d?)(?<x>X*)(?<end>[SML])(?=\z|[^A-Za-z])", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Letter();
}
