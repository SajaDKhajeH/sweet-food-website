using Orak.Modules.Studio.Services;

namespace Orak.Web.Public;

/// <summary>
/// The files of films, in pieces as a player asks for them. A private one needs the ticket of its link on every request, so
/// it stops with the link; none is handed out as a page or a download (STUDIO.md §5).
/// </summary>
internal static class FilmEndpoints
{
    private const string ContentType = "video/mp4";

    private static readonly string[] Reads = [HttpMethods.Get, HttpMethods.Head];

    /// <summary>A player asks for many pieces of one film.</summary>
    public static bool IsFilm(PathString path) =>
        path.StartsWithSegments(StudioPath.PublicFilm.TrimEnd('/'))
        || (path.StartsWithSegments(StudioPath.Viewing.TrimEnd('/')) && path.Value!.Contains("/film/", StringComparison.OrdinalIgnoreCase));

    public static void MapFilms(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapMethods(
            StudioPath.PublicFilm + "{id:guid}",
            Reads,
            async (Guid id, HttpContext context, StudioSiteReader site) =>
            {
                context.Response.Headers.CacheControl = "public, max-age=3600";
                return Answer(context, await site.OpenPublicFilmAsync(id, context.RequestAborted));
            });

        endpoints.MapMethods(
            StudioPath.Viewing + "{token}/film/{id:guid}",
            Reads,
            async (string token, Guid id, HttpContext context, ViewingService viewing) =>
            {
                context.Response.Headers.CacheControl = "private, no-store";
                return IsForPlayer(context.Request)
                    ? Answer(context, await viewing.OpenFilmAsync(token, ViewingCookie.Read(context.Request), id, context.RequestAborted))
                    : Results.NotFound();
            });
    }

    /// <summary>Every browser of today says what a file is for. An old one says nothing, and is believed.</summary>
    private static bool IsForPlayer(HttpRequest request) =>
        request.Headers["Sec-Fetch-Dest"] is not { Count: > 0 } purpose || purpose == "video";

    private static IResult Answer(HttpContext context, Stream? film)
    {
        if (film is null)
        {
            context.Response.Headers.CacheControl = "no-store";
            return Results.NotFound();
        }

        // Shown by our own pages only, and never offered as a download.
        context.Response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
        context.Response.Headers.ContentDisposition = "inline";
        return Results.File(film, ContentType, enableRangeProcessing: true);
    }
}
