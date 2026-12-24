using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Authorization;
using Orak.Web.Common;

namespace Orak.Web.Cms;

/// <summary>The photos of the garments that are sewn to measure, for the staff of the shop (ADR-0027).</summary>
internal static class SewingPhotoEndpoint
{
    public static string AddressOf(Guid id, string variant) => $"/shop/sewing/photos/{id:N}/{variant}";

    public static void MapSewingPhotos(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPrivateImages(
                "/shop/sewing/photos/{id:guid}/{variant}",
                (context, id, variant, acceptsWebp) => context.RequestServices.GetRequiredService<SewingService>()
                    .OpenPhotoAsync(id, variant, acceptsWebp, context.RequestAborted))
            .RequireAuthorization(Policies.RequireTenantStaff);
}
