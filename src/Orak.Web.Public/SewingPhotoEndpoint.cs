using Orak.Modules.Shop.Services;
using Orak.Web.Common;

namespace Orak.Web.Public;

/// <summary>The photos of the garments of an order, for whoever has its link (SHOP.md §12.5, ADR-0027).</summary>
internal static class SewingPhotoEndpoint
{
    /// <summary>One order has many of them, as a page has images.</summary>
    public static bool IsPhoto(PathString path) =>
        path.StartsWithSegments("/order") && path.Value!.Contains("/photo/", StringComparison.OrdinalIgnoreCase);

    public static void MapSewingPhotos(this IEndpointRouteBuilder endpoints) => endpoints.MapPrivateImages(
        "/order/{accessToken}/photo/{id:guid}/{variant}",
        (context, id, variant, acceptsWebp) => context.RequestServices.GetRequiredService<SewingReader>()
            .OpenPhotoAsync((string)context.GetRouteValue("accessToken")!, id, variant, acceptsWebp, context.RequestAborted));
}
