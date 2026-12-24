using System.Collections.Frozen;
using Orak.SharedKernel.Tenancy;

namespace Orak.SharedKernel.Verticals;

/// <summary>
/// The features of one vertical. A block type is available when its required module is enabled. A path is refused
/// only when it belongs to a module that is not enabled: any other path is a page or a core route.
/// </summary>
public sealed class VerticalDefinition(
    Vertical vertical,
    IEnumerable<VerticalModule> modules,
    IEnumerable<string> themeIds,
    IEnumerable<string> refusedPublicPaths,
    IEnumerable<string> refusedCmsPaths)
{
    private readonly string[][] _refusedPublic = [.. refusedPublicPaths.Select(Split)];
    private readonly string[][] _refusedCms = [.. refusedCmsPaths.Select(Split)];

    public Vertical Vertical { get; } = vertical;

    public IReadOnlySet<VerticalModule> Modules { get; } = modules.ToFrozenSet();

    /// <summary>Theme ids the tenant can choose from; the first is the default.</summary>
    public IReadOnlyList<string> ThemeIds { get; } = [.. themeIds];

    public bool HasModule(VerticalModule module) => Modules.Contains(module);

    /// <param name="path">A decoded path of the public site, such as <c>/products/cake</c>.</param>
    public bool AllowsPublicPath(string path) => !IsBelow(_refusedPublic, path);

    /// <param name="path">A decoded path of the CMS. Also decides which menu entries are shown.</param>
    public bool AllowsCmsPath(string path) => !IsBelow(_refusedCms, path);

    // Whole segments: "shop/length-guide" is not the beginning of "shop/length-guides".
    private static bool IsBelow(string[][] refused, string path)
    {
        var segments = Split(path);
        return Array.Exists(refused, r => segments.Length >= r.Length
            && r.Zip(segments).All(pair => string.Equals(pair.First, pair.Second, StringComparison.OrdinalIgnoreCase)));
    }

    private static string[] Split(string path)
    {
        var end = path.AsSpan().IndexOfAny('?', '#');
        return (end < 0 ? path : path[..end]).Split('/', StringSplitOptions.RemoveEmptyEntries);
    }
}
