using Orak.Modules.Content.Services;
using Orak.Modules.Media.Services;

namespace Orak.Web.Public;

/// <summary>
/// <c>/app-icon/{name}</c>: the site on the screen of a phone, drawn from its logo or from the first letter of its name in
/// its own colour (SEO-PWA.md §2.1).
/// </summary>
internal sealed record AppIcon(string Name, AppIconShape Shape, int Size)
{
    /// <summary>For an iPhone, which takes it from the page.</summary>
    public static readonly AppIcon Apple = new("180.png", AppIconShape.Square, 180);

    /// <summary>A browser asks for the first two, Android shows the last.</summary>
    public static readonly IReadOnlyList<AppIcon> OfManifest =
    [
        new("192.png", AppIconShape.Rounded, 192),
        new("512.png", AppIconShape.Rounded, 512),
        new("512-maskable.png", AppIconShape.Maskable, 512),
    ];

    private static readonly Dictionary<string, AppIcon> ByName = OfManifest.Append(Apple).ToDictionary(icon => icon.Name);

    /// <summary>Holds all that the drawing depends on, so that a phone sees a change.</summary>
    public string AddressFor(SiteProfile site) =>
        $"/app-icon/{Name}?v="
        + (SiteIcon.LogoOf(site) is { } logo
            ? logo.Id.ToString("N")
            : $"{SiteIcon.ColorOf(site).TrimStart('#')}-{(SiteIcon.Letter(site) is { } letter ? char.ConvertToUtf32(letter, 0) : 0):x}");

    public static void MapAll(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/app-icon/{name}", async (
            string name, HttpContext context, ISiteProfileReader sites, IAppIconPainter painter) =>
        {
            if (!ByName.TryGetValue(name, out var icon))
            {
                return Results.NotFound();
            }

            var site = await sites.GetAsync(context.RequestAborted);
            var look = new AppIconLook(SiteIcon.ColorOf(site), SiteIcon.Letter(site), SiteIcon.LogoOf(site)?.Id);
            var png = await painter.PaintAsync(look, icon.Shape, icon.Size, context.RequestAborted);

            // Not for ever: the version is not looked at, so this is what the site looks like now.
            context.Response.Headers.CacheControl = "public, max-age=86400";
            return Results.Bytes(png, "image/png");
        }).CacheOutput(PageCachePolicy.Plain);
}
