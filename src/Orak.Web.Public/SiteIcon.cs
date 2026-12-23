using System.Globalization;
using System.Net;
using Orak.Modules.Content.Services;
using Orak.Web.Common;

namespace Orak.Web.Public;

/// <summary>
/// The picture of the site in a tab: its logo, or <c>/icon.svg</c> with the first letter of its name in its own colour.
/// </summary>
internal static class SiteIcon
{
    private const string Path = "/icon.svg";

    /// <summary>The colour of the theme (<c>--color-primary</c>).</summary>
    private const string DefaultColor = "#1f4e5f";

    /// <returns>Null for a name without a letter or digit.</returns>
    public static string? AddressFor(SiteProfile site)
    {
        // A long logo cannot be read in a tab.
        if (site.Logo is { Width: > 0, Height: > 0 } logo && logo.Width <= logo.Height * 1.5 && logo.Height <= logo.Width * 1.5)
        {
            return MediaEndpoint.AddressOf(logo.Id, "thumb");
        }

        return Letter(site) is { } letter ? $"{Path}?v={Version(site, letter)}" : null;
    }

    public static void MapSiteIcon(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(Path, async (HttpContext context, ISiteProfileReader sites) =>
        {
            var site = await sites.GetAsync(context.RequestAborted);
            if (Letter(site) is not { } letter)
            {
                return Results.NotFound();
            }

            // As with the stylesheet of the tenant: the current version never changes its content.
            context.Response.Headers.CacheControl =
                context.Request.Query["v"] == Version(site, letter) ? "public, max-age=31536000, immutable" : "no-cache";
            return Results.Text(
                $"""
                <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64">
                <rect width="64" height="64" rx="14" fill="{site.PrimaryColor ?? DefaultColor}"/>
                <text x="32" y="32" dominant-baseline="central" font-family="Tahoma, sans-serif" font-size="36" font-weight="700" text-anchor="middle" fill="#fff">{WebUtility.HtmlEncode(letter)}</text>
                </svg>
                """,
                "image/svg+xml");
        });

    private static string? Letter(SiteProfile site)
    {
        var elements = StringInfo.GetTextElementEnumerator(site.BusinessName);
        while (elements.MoveNext())
        {
            if (char.IsLetterOrDigit(elements.GetTextElement(), 0))
            {
                return elements.GetTextElement();
            }
        }

        return null;
    }

    private static string Version(SiteProfile site, string letter) =>
        $"{(site.PrimaryColor ?? DefaultColor).TrimStart('#')}-{char.ConvertToUtf32(letter, 0):x}";
}
