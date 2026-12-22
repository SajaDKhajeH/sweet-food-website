using Microsoft.EntityFrameworkCore;
using Orak.Persistence;

namespace Orak.Modules.Shop.Services;

/// <summary>Lists every page of the shop that visitors can see, newest change first.</summary>
public sealed class ShopSitemapReader(OrakDbContext db)
{
    /// <summary>A sitemap may hold 50,000 addresses; the rest is left to the other lists and the fixed pages.</summary>
    private const int MaxProducts = 45_000;

    private const int MaxOthers = 2_000;

    public async Task<ShopSitemap> GetAsync(CancellationToken ct)
    {
        var categories = await ShopCatalogReader.PublishedCategories(db)
            .OrderByDescending(c => c.UpdatedAt ?? c.CreatedAt).Take(MaxOthers)
            .Select(c => new ShopSitemapEntry(c.Slug, c.UpdatedAt ?? c.CreatedAt)).ToListAsync(ct);
        var products = await ShopCatalogReader.Published(db)
            .OrderByDescending(p => p.UpdatedAt ?? p.CreatedAt).Take(MaxProducts)
            .Select(p => new ShopSitemapEntry(p.Slug, p.UpdatedAt ?? p.CreatedAt)).ToListAsync(ct);
        var pages = await StorePageReader.Published(db)
            .OrderByDescending(p => p.UpdatedAt ?? p.CreatedAt).Take(MaxOthers)
            .Select(p => new ShopSitemapEntry(p.Slug, p.UpdatedAt ?? p.CreatedAt)).ToListAsync(ct);
        return new ShopSitemap(categories, products, pages);
    }
}
