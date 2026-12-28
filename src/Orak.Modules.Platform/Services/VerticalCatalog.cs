using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Platform.Services;

/// <summary>The single registration point of verticals (ADDING-A-VERTICAL.md §2).</summary>
internal sealed class VerticalCatalog : IVerticalCatalog
{
    private const string BaseTheme = "orak-base";

    // The routes each module owns, by the beginning of the path: BAKERY.md §2, COOKING-TEACHER.md §2, SHOP.md §2,
    // STUDIO.md §2, CMS-UX.md §2.
    private static readonly ModuleRoutes[] Routes =
    [
        new(VerticalModule.Bakery, ["products", "branches", "cake-request", "order-request"], ["bakery"]),
        new(VerticalModule.CookingTeacher, ["instructor", "courses", "course-registration"], ["cooking"]),
        new(VerticalModule.Shop, ["shop", "p", "cart", "checkout", "order", "account", "favorites"], ["shop"]),
        new(VerticalModule.Fabric, [], ["shop/length-guide"]),
        new(VerticalModule.Clothing, [], ["shop/size-charts", "shop/sewing"]),
        new(VerticalModule.Studio, ["services", "portfolio", "request", "v", "film"], ["studio"]),
    ];

    private static readonly Dictionary<Vertical, VerticalDefinition> Definitions = new[]
    {
        Define(Vertical.Bakery, [VerticalModule.Bakery], "orak-bakery", BaseTheme),
        Define(Vertical.CookingTeacher, [VerticalModule.CookingTeacher], BaseTheme),
        Define(Vertical.FabricShop, [VerticalModule.Shop, VerticalModule.Fabric], BaseTheme),
        Define(Vertical.Studio, [VerticalModule.Studio], BaseTheme),
        Define(Vertical.GeneralShop, [VerticalModule.Shop], BaseTheme),
        Define(Vertical.ClothingShop, [VerticalModule.Shop, VerticalModule.Clothing], BaseTheme),
    }.ToDictionary(d => d.Vertical);

    public VerticalDefinition Get(Vertical vertical) =>
        Definitions.TryGetValue(vertical, out var definition)
            ? definition
            : throw new ArgumentOutOfRangeException(nameof(vertical), vertical, "The vertical is not in the catalogue.");

    public IReadOnlyList<Vertical> ListWith(VerticalModule module) =>
        [.. Definitions.Values.Where(d => d.HasModule(module)).Select(d => d.Vertical)];

    private static VerticalDefinition Define(Vertical vertical, VerticalModule[] modules, params string[] themeIds)
    {
        var refused = Routes.Where(r => !modules.Contains(r.Module)).ToList();
        return new VerticalDefinition(
            vertical,
            [VerticalModule.Core, .. modules],
            themeIds,
            refused.SelectMany(r => r.PublicPaths),
            refused.SelectMany(r => r.CmsPaths));
    }

    private sealed record ModuleRoutes(VerticalModule Module, string[] PublicPaths, string[] CmsPaths);
}
