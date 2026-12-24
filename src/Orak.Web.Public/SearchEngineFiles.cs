using System.Xml.Linq;
using Orak.Modules.Shop.Services;
using Orak.Modules.Studio.Services;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Verticals;

namespace Orak.Web.Public;

/// <summary>
/// <c>/robots.txt</c> and <c>/sitemap.xml</c> (SEO-PWA.md §1.2). A request on another host was redirected before it got
/// here, so both speak of the primary one.
/// </summary>
internal static class SearchEngineFiles
{
    private const string SitemapPath = "/sitemap.xml";

    private static readonly XNamespace Sitemaps = "http://www.sitemaps.org/schemas/sitemap/0.9";

    private static readonly string[] Reads = [HttpMethods.Get, HttpMethods.Head];

    public static void MapSearchEngineFiles(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapMethods("/robots.txt", Reads, (HttpContext context, ITenantContext tenantContext) =>
            Results.Text(
                IsReady(tenantContext)
                    ? $"User-agent: *\nAllow: /\nDisallow: /__preview/\nDisallow: /forms/\n\nSitemap: {context.Request.Origin()}{SitemapPath}\n"
                    : "User-agent: *\nDisallow: /\n"));

        endpoints.MapMethods(SitemapPath, Reads, async (HttpContext context, ITenantContext tenantContext, TenantModules modules, ShopSitemapReader shops, StudioSitemapReader studios) =>
        {
            if (!IsReady(tenantContext))
            {
                return Results.NotFound();
            }

            var shop = modules.Has(VerticalModule.Shop) ? await shops.GetAsync(context.RequestAborted) : null;
            var studio = modules.Has(VerticalModule.Studio) ? await studios.GetAsync(context.RequestAborted) : null;
            return Results.Text(Sitemap(context.Request.Origin(), shop, studio), "application/xml");
        }).CacheOutput(PageCachePolicy.Plain);
    }

    private static string Sitemap(string origin, ShopSitemap? shop, StudioSitemap? studio)
    {
        var addresses = new List<XElement> { Address(origin + "/") };
        if (shop is not null)
        {
            addresses.Add(Address(origin + ShopAddress.All));
            addresses.AddRange(shop.Categories.Select(c => Address(origin + ShopAddress.Category(c.Slug), c.ChangedAt)));
            addresses.AddRange(shop.Products.Select(p => Address(origin + ShopAddress.Product(p.Slug), p.ChangedAt)));
            addresses.AddRange(shop.Pages.Select(p => Address(origin + ShopAddress.Page(p.Slug), p.ChangedAt)));
        }

        if (studio is not null)
        {
            string[] pages = [.. studio.Offerings.Count > 0 ? new[] { StudioPath.Offerings } : [], .. studio.Works.Count > 0 ? new[] { StudioPath.Portfolio } : [], .. studio.HasAbout ? new[] { StudioPath.About } : [], StudioPath.Contact, StudioPath.Request];
            addresses.AddRange(pages.Select(p => Address(origin + p)));
            addresses.AddRange(studio.Offerings.Select(o => Address(origin + StudioAddress.Offering(o.Slug), o.ChangedAt)));
            addresses.AddRange(studio.Works.Select(w => Address(origin + StudioAddress.Work(w.Slug), w.ChangedAt)));
        }

        return $"""<?xml version="1.0" encoding="UTF-8"?>{new XElement(Sitemaps + "urlset", addresses).ToString(SaveOptions.DisableFormatting)}""";
    }

    private static XElement Address(string address, DateTimeOffset? changedAt = null) => new(
        Sitemaps + "url",
        new XElement(Sitemaps + "loc", address),
        changedAt is { } at ? new XElement(Sitemaps + "lastmod", at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture)) : null);

    private static bool IsReady(ITenantContext tenantContext) => tenantContext.Tenant?.Status == TenantStatus.Active;
}
