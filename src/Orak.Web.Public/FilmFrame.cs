using Microsoft.Extensions.Options;
using Orak.SharedKernel.Configuration;

namespace Orak.Web.Public;

/// <summary>The players of video services, the only pages of others that a page of a studio may show inside (STUDIO.md §5).</summary>
internal static class FilmFrame
{
    /// <summary>Lets this response, and no other, show such a player. The header stays with the page in the cache.</summary>
    public static void Allow(HttpContext context)
    {
        var hosts = context.RequestServices.GetRequiredService<IOptions<StudioOptions>>().Value.AllowedEmbedHosts;
        context.Response.Headers.ContentSecurityPolicy = SecurityHeadersMiddleware.Policy(
            images: null, frames: string.Join(' ', hosts.SelectMany(h => new[] { $"https://{h}", $"https://*.{h}" })));
    }
}
