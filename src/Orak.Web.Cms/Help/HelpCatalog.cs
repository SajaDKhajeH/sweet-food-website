using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Orak.Web.Cms.Help;

/// <summary>
/// The help as it was written, the same for every tenant. The texts are embedded files, because code has no Persian text.
/// </summary>
internal static class HelpCatalog
{
    private const string Folder = "Orak.Web.Cms.Help.";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
    };

    private static readonly IndexFile Index = Read<IndexFile>("index.json");

    /// <summary>In the order of the list.</summary>
    public static IReadOnlyList<HelpGroup> Groups { get; } =
    [
        .. Index.Groups.Select(g => new HelpGroup(
            g.Title,
            [.. g.Topics.Select(slug => Read<HelpTopic>($"Topics.{slug}.json") with { Slug = slug })])),
    ];

    public static FrozenDictionary<string, HelpTopic> Topics { get; } =
        Groups.SelectMany(g => g.Topics).ToFrozenDictionary(t => t.Slug, StringComparer.Ordinal);

    /// <summary>The first one that fits an address counts.</summary>
    public static IReadOnlyList<HelpPage> Pages => Index.Pages;

    /// <summary>Words of a question that say nothing about its subject.</summary>
    public static IReadOnlyList<string> IgnoredWords => Index.IgnoredWords;

    /// <summary>By name; written by tools/panel-help together with the pictures.</summary>
    public static FrozenDictionary<string, HelpImage> Images { get; } =
        Read<Dictionary<string, HelpImage>>("images.json").ToFrozenDictionary(StringComparer.Ordinal);

    /// <param name="path">Of a page of the panel, without a query.</param>
    /// <returns>Null for a page that the help does not know.</returns>
    public static HelpPage? PageAt(string path)
    {
        var segments = Split(path);
        return Pages.FirstOrDefault(page => Fits(Split(page.Path), segments));
    }

    private static bool Fits(string[] wanted, string[] segments) =>
        wanted.Length == 0
            ? segments.Length == 0
            : wanted.Length <= segments.Length
                && wanted.Zip(segments).All(pair => pair.First == "*" || string.Equals(pair.First, pair.Second, StringComparison.OrdinalIgnoreCase));

    private static string[] Split(string path) => path.Split('/', StringSplitOptions.RemoveEmptyEntries);

    private static T Read<T>(string file)
    {
        using var stream = typeof(HelpCatalog).Assembly.GetManifestResourceStream(Folder + file)
            ?? throw new InvalidOperationException($"{Folder}{file} is not embedded.");
        return JsonSerializer.Deserialize<T>(stream, Options)!;
    }

    private sealed record IndexFile(
        IReadOnlyList<GroupEntry> Groups, IReadOnlyList<HelpPage> Pages, IReadOnlyList<string> IgnoredWords);

    private sealed record GroupEntry(string Title, IReadOnlyList<string> Topics);
}
