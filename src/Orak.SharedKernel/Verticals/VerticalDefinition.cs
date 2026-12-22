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
    IEnumerable<string> refusedPublicSegments,
    IEnumerable<string> refusedCmsSegments)
{
    private readonly FrozenSet<string> _refusedPublic = refusedPublicSegments.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
    private readonly FrozenSet<string> _refusedCms = refusedCmsSegments.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public Vertical Vertical { get; } = vertical;

    public IReadOnlySet<VerticalModule> Modules { get; } = modules.ToFrozenSet();

    /// <summary>Theme ids the tenant can choose from; the first is the default.</summary>
    public IReadOnlyList<string> ThemeIds { get; } = [.. themeIds];

    public bool HasModule(VerticalModule module) => Modules.Contains(module);

    /// <param name="path">A decoded path of the public site, such as <c>/products/cake</c>.</param>
    public bool AllowsPublicPath(string path) => !_refusedPublic.Contains(FirstSegment(path));

    /// <param name="path">A decoded path of the CMS. Also decides which menu entries are shown.</param>
    public bool AllowsCmsPath(string path) => !_refusedCms.Contains(FirstSegment(path));

    private static string FirstSegment(string path)
    {
        var trimmed = path.TrimStart('/');
        var end = trimmed.AsSpan().IndexOfAny('/', '?', '#');
        return end < 0 ? trimmed : trimmed[..end];
    }
}
