using Orak.Modules.Content.Services;

namespace Orak.Web.Public;

/// <summary>
/// <c>/theme.css</c>: the tenant's own values for the tokens of the theme (DESIGN-SYSTEM.md §2). A file of its own,
/// because the CSP forbids inline styles.
/// </summary>
internal static class TenantStylesheet
{
    /// <summary>Of the current colours; not kept for long.</summary>
    public const string Path = "/theme.css";

    /// <returns>The address to link to, or null if the tenant changed nothing.</returns>
    public static string? AddressFor(SiteProfile site) => Version(site) is { } version ? $"{Path}?v={version}" : null;

    public static void MapTenantStylesheet(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(Path, async (HttpContext context, ISiteProfileReader sites) =>
        {
            var site = await sites.GetAsync(context.RequestAborted);
            if (Version(site) is not { } version)
            {
                return Results.NotFound();
            }

            // An address with the current version never changes its content; any other may.
            context.Response.Headers.CacheControl =
                context.Request.Query["v"] == version ? "public, max-age=31536000, immutable" : "no-cache";
            return Results.Text(
                $$"""
                :root { --color-primary: {{site.PrimaryColor}}; }
                @media screen { :root[data-theme="dark"] { --color-primary: {{site.PrimaryColorInDark}}; } }

                """,
                "text/css");
        });

    // Both values: a browser keeps the file for a year, so another way to reckon the second one needs another address.
    private static string? Version(SiteProfile site) =>
        site.PrimaryColor is null ? null : $"{site.PrimaryColor}-{site.PrimaryColorInDark}".Replace("#", string.Empty, StringComparison.Ordinal);
}
