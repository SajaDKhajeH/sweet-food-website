using Microsoft.Net.Http.Headers;
using Orak.Modules.Media.Services;

namespace Orak.Web.Common;

/// <summary>
/// <c>/media/{id}/{variant}</c>: the images of the request's tenant (ADR-0009). Both apps have it: visitors see them on
/// the site, and staff while they edit.
/// </summary>
internal static class MediaEndpoint
{
    private const string Webp = "image/webp";

    private static readonly string[] Reads = [HttpMethods.Get, HttpMethods.Head];

    public static string AddressOf(Guid id, string variant) => $"/media/{id:N}/{variant}";

    /// <param name="endpoints">The app.</param>
    /// <param name="cacheScope"><c>public</c>, or <c>private</c> where the reader has to be signed in.</param>
    public static IEndpointConventionBuilder MapMedia(this IEndpointRouteBuilder endpoints, string cacheScope) =>
        endpoints.MapMethods(
            "/media/{id:guid}/{variant}",
            Reads,

            // The content behind an address never changes, only the format depends on the browser.
            async (Guid id, string variant, HttpContext context, IMediaReader media) => Answer(
                context,
                await media.OpenAsync(id, variant, AcceptsWebp(context.Request), context.RequestAborted),
                $"{cacheScope}, max-age=31536000, immutable"));

    /// <summary>
    /// Images that belong to one customer (ADR-0027). The browser may keep one, but asks each time whether it may still show
    /// it, and nobody between may keep it.
    /// </summary>
    /// <param name="endpoints">The app.</param>
    /// <param name="pattern">Of the address, with <c>{id:guid}</c> and <c>{variant}</c>.</param>
    /// <param name="open">Decides who may see the image: whether the browser takes WebP is its last argument.</param>
    public static IEndpointConventionBuilder MapPrivateImages(
        this IEndpointRouteBuilder endpoints, string pattern, Func<HttpContext, Guid, string, bool, Task<MediaFile?>> open) =>
        endpoints.MapMethods(
            pattern,
            Reads,
            async (Guid id, string variant, HttpContext context) =>
            {
                context.Response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
                context.Response.Headers["Referrer-Policy"] = "no-referrer";
                context.Response.Headers["X-Robots-Tag"] = "noindex";
                return Answer(context, await open(context, id, variant, AcceptsWebp(context.Request)), "private, no-cache");
            });

    private static bool AcceptsWebp(HttpRequest request) =>
        request.GetTypedHeaders().Accept.Any(a => a.MediaType == Webp && a.Quality != 0);

    private static IResult Answer(HttpContext context, MediaFile? file, string cacheControl)
    {
        if (file is null)
        {
            return Results.NotFound();
        }

        var headers = context.Response.Headers;
        headers.CacheControl = cacheControl;
        headers.Vary = HeaderNames.Accept;
        headers.XContentTypeOptions = "nosniff";
        return Results.Stream(file.Content, file.ContentType, entityTag: new EntityTagHeaderValue($"\"{file.Id:N}\""));
    }
}
