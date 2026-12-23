using System.Text.Json;
using System.Text.Json.Serialization;
using Orak.Modules.Content.Services;
using Orak.Modules.Media.Services;

namespace Orak.Web.Public;

/// <summary><c>/manifest.webmanifest</c>: under which name, icon and colour a phone installs the site (SEO-PWA.md §2.1).</summary>
internal static class WebManifest
{
    public const string Path = "/manifest.webmanifest";

    private static readonly JsonSerializerOptions Format = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static void MapWebManifest(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(Path, async (HttpContext context, ISiteProfileReader sites) =>
        {
            var site = await sites.GetAsync(context.RequestAborted);
            context.Response.Headers.CacheControl = "public, max-age=3600";
            return Results.Json(Describe(site), Format, "application/manifest+json");
        }).CacheOutput(PageCachePolicy.Plain);

    private static object Describe(SiteProfile site) => new
    {
        // No short name: a phone cuts a long one better than we could, and shows what it cut.
        Name = site.BusinessName,
        Description = site.DefaultSeoDescription ?? site.Tagline,
        Lang = "fa",
        Dir = "rtl",
        Id = "/",
        StartUrl = "/",
        Scope = "/",
        Display = "standalone",
        ThemeColor = SiteIcon.ColorOf(site),
        BackgroundColor = "#ffffff",
        Icons = AppIcon.OfManifest.Select(icon => new
        {
            Src = icon.AddressFor(site),
            Sizes = $"{icon.Size}x{icon.Size}",
            Type = "image/png",
            Purpose = icon.Shape == AppIconShape.Maskable ? "maskable" : "any",
        }),
    };
}
