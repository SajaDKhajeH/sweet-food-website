using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Platform.Services;

/// <summary>The single registration point of verticals (ADDING-A-VERTICAL.md §2).</summary>
internal sealed class VerticalCatalog : IVerticalCatalog
{
    private const string BaseTheme = "orak-base";

    // The routes each module owns, by first path segment: BAKERY.md §2, COOKING-TEACHER.md §2, SHOP.md §2,
    // STUDIO.md §2, CMS-UX.md §2.
    private static readonly ModuleRoutes[] Routes =
    [
        new(VerticalModule.Bakery, ["products", "branches", "cake-request", "order-request"], ["bakery"]),
        new(VerticalModule.CookingTeacher, ["instructor", "courses", "course-registration"], ["cooking"]),
        new(VerticalModule.Shop, ["shop", "p", "cart", "checkout", "order", "account"], ["shop"]),
        new(VerticalModule.Studio, ["services", "portfolio", "request", "v", "film"], ["studio"]),
    ];

    private static readonly Dictionary<Vertical, VerticalDefinition> Definitions = new[]
    {
        Define(Vertical.Bakery, VerticalModule.Bakery, "orak-bakery", BaseTheme),
        Define(Vertical.CookingTeacher, VerticalModule.CookingTeacher, BaseTheme),
        Define(Vertical.Shop, VerticalModule.Shop, BaseTheme),
        Define(Vertical.Studio, VerticalModule.Studio, BaseTheme),
    }.ToDictionary(d => d.Vertical);

    public VerticalDefinition Get(Vertical vertical) =>
        Definitions.TryGetValue(vertical, out var definition)
            ? definition
            : throw new ArgumentOutOfRangeException(nameof(vertical), vertical, "The vertical is not in the catalogue.");

    private static VerticalDefinition Define(Vertical vertical, VerticalModule module, params string[] themeIds)
    {
        var refused = Routes.Where(r => r.Module != module).ToList();
        return new VerticalDefinition(
            vertical,
            [VerticalModule.Core, module],
            themeIds,
            refused.SelectMany(r => r.PublicSegments),
            refused.SelectMany(r => r.CmsSegments));
    }

    private sealed record ModuleRoutes(VerticalModule Module, string[] PublicSegments, string[] CmsSegments);
}
