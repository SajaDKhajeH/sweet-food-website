using Orak.Modules.Studio.Services;
using Orak.SharedKernel.Authorization;

namespace Orak.Web.Cms;

/// <summary>The stored films of a studio, for its staff to look at while they edit.</summary>
internal static class FilmEndpoint
{
    public static string AddressOf(Guid id) => $"/studio/films/{id}/file";

    public static void MapFilms(this IEndpointRouteBuilder endpoints) => endpoints.MapGet(
        "/studio/films/{id:guid}/file",
        async (Guid id, HttpContext context, FilmService films) =>
        {
            context.Response.Headers.CacheControl = "private, no-store";
            return await films.OpenAsync(id, context.RequestAborted) is { IsSuccess: true } film
                ? Results.File(film.Value, "video/mp4", enableRangeProcessing: true)
                : Results.NotFound();
        }).RequireAuthorization(Policies.RequireTenantStaff);
}
