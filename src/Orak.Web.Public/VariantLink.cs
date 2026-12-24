using Orak.Modules.Shop.Services;

namespace Orak.Web.Public;

/// <summary>
/// The address in a message about a size that is back: the one of its product has the name in Persian, which is too long
/// for the provider (SHOP.md §10).
/// </summary>
internal static class VariantLink
{
    public static void MapVariantLink(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet($"{ShopPath.Variant}{{id:guid}}", async (Guid id, ShopCatalogReader catalog, CancellationToken ct) =>
            await catalog.FindSlugAsync(id, ct) is { } slug ? Results.Redirect(ShopAddress.Variant(slug, id)) : Results.NotFound());
}
