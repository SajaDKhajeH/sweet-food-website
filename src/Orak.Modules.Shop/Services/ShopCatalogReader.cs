using Microsoft.EntityFrameworkCore;
using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Publishing;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// What visitors see of the catalogue: published products in published categories (SHOP.md §3). Every method takes the
/// same number of queries, however many products there are.
/// </summary>
public sealed class ShopCatalogReader(OrakDbContext db, IMediaReader media)
{
    public const int PageSize = 24;
    private const int HomeCount = 8;
    private const int RelatedCount = 4;

    private IQueryable<ShopCategory> Categories => PublishedCategories(db);

    private IQueryable<ShopProduct> Products => Published(db);

    internal static IQueryable<ShopProduct> Published(OrakDbContext db)
    {
        var categories = PublishedCategories(db);
        return db.Set<ShopProduct>().AsNoTracking()
            .Where(p => p.Status == PublishStatus.Published && categories.Any(c => c.Id == p.CategoryId));
    }

    public async Task<ShopHome> GetHomeAsync(CancellationToken ct)
    {
        var hero = await db.Set<ShopSettings>().AsNoTracking().SingleOrDefaultAsync(ct);
        var categories = await CategoryRowsAsync(ct);
        var featured = await Rows(Sorted(Products.Where(p => p.IsFeatured), ShopProductSort.Newest).Take(HomeCount)).ToListAsync(ct);
        var newest = await Rows(Sorted(Products, ShopProductSort.Newest).Take(HomeCount)).ToListAsync(ct);

        var images = await FindImagesAsync(
            [hero?.HeroMediaId, .. categories.Select(c => c.ImageId), .. featured.Concat(newest).Select(p => p.ImageId)], ct);
        return new ShopHome(
            hero?.HeroTitle,
            hero?.HeroText,
            Image(images, hero?.HeroMediaId),
            Cards(categories, images),
            Cards(featured, images),
            Cards(newest, images));
    }

    /// <returns>In the order of the staff.</returns>
    public async Task<IReadOnlyList<ShopCategoryCard>> ListCategoriesAsync(CancellationToken ct)
    {
        var categories = await CategoryRowsAsync(ct);
        return Cards(categories, await FindImagesAsync(categories.Select(c => c.ImageId), ct));
    }

    public Task<ShopCategoryDetails?> FindCategoryAsync(string slug, CancellationToken ct) =>
        Categories
            .Where(c => c.Slug == slug)
            .Select(c => new ShopCategoryDetails(c.Id, c.Name, c.Slug, c.DescriptionHtml, c.SeoTitle, c.SeoDescription))
            .SingleOrDefaultAsync(ct);

    /// <param name="categoryId">Null for the products of all categories.</param>
    /// <param name="sort">The order.</param>
    /// <param name="page">Counted from 1.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<ShopProductCards> ListProductsAsync(Guid? categoryId, ShopProductSort sort, int page, CancellationToken ct)
    {
        var products = categoryId is { } category ? Products.Where(p => p.CategoryId == category) : Products;
        var total = await products.CountAsync(ct);
        var skip = (Math.Max(page, 1) - 1L) * PageSize;
        if (skip >= total)
        {
            return new ShopProductCards([], total);
        }

        var rows = await Rows(Sorted(products, sort).Skip((int)skip).Take(PageSize)).ToListAsync(ct);
        return new ShopProductCards(Cards(rows, await FindImagesAsync(rows.Select(r => r.ImageId), ct)), total);
    }

    public async Task<ShopProductDetails?> FindProductAsync(string slug, CancellationToken ct)
    {
        var found = await Products
            .Where(p => p.Slug == slug)
            .Join(Categories, p => p.CategoryId, c => c.Id, (p, c) => new { Product = p, c.Name, c.Slug })
            .SingleOrDefaultAsync(ct);
        if (found is null)
        {
            return null;
        }

        var product = found.Product;
        var variants = await db.Set<ShopProductVariant>().AsNoTracking()
            .Where(v => v.ProductId == product.Id && v.IsActive).OrderBy(v => v.SortOrder).ToListAsync(ct);
        var gallery = await db.Set<ShopProductImage>().AsNoTracking()
            .Where(i => i.ProductId == product.Id).OrderBy(i => i.SortOrder).Select(i => i.MediaAssetId).ToListAsync(ct);
        var others = Products.Where(p => p.CategoryId == product.CategoryId && p.Id != product.Id);
        var related = await Rows(Sorted(others, ShopProductSort.Arranged).Take(RelatedCount)).ToListAsync(ct);

        var images = await FindImagesAsync(
            [.. gallery, .. variants.Select(v => v.ImageMediaId), .. related.Select(r => r.ImageId)], ct);
        return new ShopProductDetails(
            product.Name,
            product.Slug,
            found.Name,
            found.Slug,
            product.ShortDescription,
            product.DescriptionHtml,
            product.SaleUnit,
            product.UnitPriceRial / ShopProductValidator.RialPerToman,
            product.MinQuantity,
            product.QuantityStep,
            product.WidthCm,
            product.Composition,
            product.UsageText,
            product.CareText,
            product.SeoTitle,
            product.SeoDescription,
            [.. gallery.Select(id => Image(images, id)).OfType<MediaImage>()],
            [
                .. variants.Select(v => new ShopProductColor(
                    v.Id,
                    v.ColorName,
                    v.ColorHex,
                    SaleQuantity.Available(v.StockQuantity, product.MinQuantity, product.QuantityStep),
                    Image(images, v.ImageMediaId))),
            ],
            Cards(related, images));
    }

    internal static IQueryable<ShopCategory> PublishedCategories(OrakDbContext db) =>
        db.Set<ShopCategory>().AsNoTracking().Where(c => c.Status == PublishStatus.Published);

    private static IQueryable<ShopProduct> Sorted(IQueryable<ShopProduct> products, ShopProductSort sort)
    {
        var sorted = sort switch
        {
            ShopProductSort.Arranged => products.OrderBy(p => p.SortOrder).ThenByDescending(p => p.CreatedAt),
            ShopProductSort.PriceAscending => products.OrderBy(p => p.UnitPriceRial).ThenByDescending(p => p.CreatedAt),
            ShopProductSort.PriceDescending => products.OrderByDescending(p => p.UnitPriceRial).ThenByDescending(p => p.CreatedAt),
            _ => products.OrderByDescending(p => p.CreatedAt),
        };
        return sorted.ThenBy(p => p.Id);
    }

    private static IQueryable<ProductRow> Rows(IQueryable<ShopProduct> products) =>
        products.Select(p => new ProductRow(
            p.Name,
            p.Slug,
            p.UnitPriceRial,
            p.SaleUnit,
            p.Variants.Any(v => v.IsActive && v.StockQuantity >= p.MinQuantity),
            p.Images.Where(i => i.IsCover).Select(i => (Guid?)i.MediaAssetId).FirstOrDefault()));

    private Task<List<CategoryRow>> CategoryRowsAsync(CancellationToken ct) =>
        Categories.OrderBy(c => c.SortOrder).ThenBy(c => c.Id)
            .Select(c => new CategoryRow(c.Name, c.Slug, c.ImageMediaId)).ToListAsync(ct);

    private Task<IReadOnlyDictionary<Guid, MediaImage>> FindImagesAsync(IEnumerable<Guid?> ids, CancellationToken ct) =>
        media.FindAsync([.. ids.OfType<Guid>().Distinct()], ct);

    private static MediaImage? Image(IReadOnlyDictionary<Guid, MediaImage> images, Guid? id) =>
        id is { } value ? images.GetValueOrDefault(value) : null;

    private static List<ShopCategoryCard> Cards(List<CategoryRow> rows, IReadOnlyDictionary<Guid, MediaImage> images) =>
        [.. rows.Select(r => new ShopCategoryCard(r.Name, r.Slug, Image(images, r.ImageId)))];

    private static List<ShopProductCard> Cards(List<ProductRow> rows, IReadOnlyDictionary<Guid, MediaImage> images) =>
    [
        .. rows.Select(r => new ShopProductCard(
            r.Name,
            r.Slug,
            r.UnitPriceRial / ShopProductValidator.RialPerToman,
            r.SaleUnit,
            r.IsAvailable,
            Image(images, r.ImageId))),
    ];

    private sealed record CategoryRow(string Name, string Slug, Guid? ImageId);

    private sealed record ProductRow(
        string Name, string Slug, decimal UnitPriceRial, SaleUnit SaleUnit, bool IsAvailable, Guid? ImageId);
}
