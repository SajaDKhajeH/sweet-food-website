using System.Globalization;
using System.Net;
using Orak.Modules.Content.Services;
using Orak.Modules.Media.Services;
using Orak.Web.Common;

namespace Orak.Web.Public;

/// <summary>
/// The picture of the site in a tab: its logo, or <c>/icon.svg</c> with the first letter of its name in its own colour.
/// </summary>
internal static class SiteIcon
{
    private const string Path = "/icon.svg";

    /// <summary>The colour of the theme (<c>--color-primary</c>).</summary>
    private const string DefaultColor = SiteSettingsService.DefaultPrimaryColor;

    public static string ColorOf(SiteProfile site) => site.PrimaryColor ?? DefaultColor;

    /// <summary>The logo if it can stand for the site in a small square; a long one cannot be read there.</summary>
    public static MediaImage? LogoOf(SiteProfile site) =>
        site.Logo is { Width: > 0, Height: > 0 } logo && logo.Width <= logo.Height * 1.5 && logo.Height <= logo.Width * 1.5
            ? logo
            : null;

    /// <returns>Null for a name without a letter or digit.</returns>
    public static string? AddressFor(SiteProfile site)
    {
        if (LogoOf(site) is { } logo)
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
                <rect width="64" height="64" rx="14" fill="{ColorOf(site)}"/>
                <text x="32" y="32" dominant-baseline="central" font-family="Tahoma, sans-serif" font-size="36" font-weight="700" text-anchor="middle" fill="#fff">{WebUtility.HtmlEncode(letter)}</text>
                </svg>
                """,
                "image/svg+xml");
        });

    /// <summary>The first one of the name.</summary>
    public static string? Letter(SiteProfile site)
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
        $"{ColorOf(site).TrimStart('#')}-{char.ConvertToUtf32(letter, 0):x}";
}
