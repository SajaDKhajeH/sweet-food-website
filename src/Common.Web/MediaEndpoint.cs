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

    public static string AddressOf(Guid id, string variant) => $"/media/{id:N}/{variant}";

    /// <param name="endpoints">The app.</param>
    /// <param name="cacheScope"><c>public</c>, or <c>private</c> where the reader has to be signed in.</param>
    public static IEndpointConventionBuilder MapMedia(this IEndpointRouteBuilder endpoints, string cacheScope) =>
        endpoints.MapMethods(
            "/media/{id:guid}/{variant}",
            [HttpMethods.Get, HttpMethods.Head],
            async (Guid id, string variant, HttpContext context, IMediaReader media) =>
            {
                var acceptsWebp = context.Request.GetTypedHeaders().Accept.Any(a => a.MediaType == Webp && a.Quality != 0);
                if (await media.OpenAsync(id, variant, acceptsWebp, context.RequestAborted) is not { } file)
                {
                    return Results.NotFound();
                }

                // The content behind an address never changes, only the format depends on the browser.
                var headers = context.Response.Headers;
                headers.CacheControl = $"{cacheScope}, max-age=31536000, immutable";
                headers.Vary = HeaderNames.Accept;
                headers.XContentTypeOptions = "nosniff";
                return Results.Stream(
                    file.Content, file.ContentType, entityTag: new EntityTagHeaderValue($"\"{file.Id:N}\""));
            });
}
