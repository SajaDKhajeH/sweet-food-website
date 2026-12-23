using Microsoft.EntityFrameworkCore;
using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// What visitors see of the catalogue: published products in published categories (SHOP.md §3). Every method takes the
/// same number of queries, however many products there are.
/// </summary>
public sealed class ShopCatalogReader(OrakDbContext db, IMediaReader media)
{
    public const int PageSize = 24;
    private const int HomeCount = 8;

    /// <summary>The products of the home page fill whole rows, of four or of two.</summary>
    private const int HomeRow = 4;

    /// <summary>The colours a card shows; it only counts the rest.</summary>
    private const int CardColors = 5;
    private const int RelatedCount = 4;

    // Compares code by code. The collation of the database gives a half-space no weight, so it could not be replaced.
    private const string BinaryCollation = "Latin1_General_100_BIN2";

    private List<CategoryRow>? _categories;

    private IQueryable<ShopCategory> Categories => PublishedCategories(db);

    private IQueryable<ShopProduct> Products => Published(db);

    internal static IQueryable<ShopProduct> Published(OrakDbContext db)
    {
        var categories = PublishedCategories(db);
        return db.Set<ShopProduct>().AsNoTracking()
            .Where(p => p.Status == PublishStatus.Published && categories.Any(c => c.Id == p.CategoryId));
    }

    /// <returns>Null while the shop has no product to show, not even one that is sold out.</returns>
    public async Task<ShopHome?> GetHomeAsync(CancellationToken ct)
    {
        var hero = await db.Set<ShopSettings>().AsNoTracking().SingleOrDefaultAsync(ct);
        var categories = await CategoryRowsAsync(ct);
        var available = Available(Products);
        var featured = await HomeRowsAsync(available.Where(p => p.IsFeatured), ct);
        var shown = featured.Select(p => p.Id).ToList();
        var newest = await HomeRowsAsync(available.Where(p => !shown.Contains(p.Id)), ct);
        if (featured.Count + newest.Count == 0 && !await Products.AnyAsync(ct))
        {
            return null;
        }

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

    /// <returns>In the order of the staff; for a menu, so without the images.</returns>
    public async Task<IReadOnlyList<ShopCategoryLink>> ListCategoryLinksAsync(CancellationToken ct) =>
        [.. (await CategoryRowsAsync(ct)).Select(c => new ShopCategoryLink(c.Name, c.Slug))];

    public Task<ShopCategoryDetails?> FindCategoryAsync(string slug, CancellationToken ct) =>
        Categories
            .Where(c => c.Slug == slug)
            .Select(c => new ShopCategoryDetails(c.Id, c.Name, c.Slug, c.DescriptionHtml, c.SeoTitle, c.SeoDescription))
            .SingleOrDefaultAsync(ct);

    /// <summary>The colours and materials of the products of a category, or of all when it is null.</summary>
    public async Task<ShopCatalogOptions> ListOptionsAsync(Guid? categoryId, CancellationToken ct)
    {
        var products = InCategory(categoryId);
        var colors = await ColorsAsync(products, ct);
        var compositions = await CompositionsAsync(products, ct);

        // The same colour can be spelled in more than one way.
        return new ShopCatalogOptions(
            [
                .. colors.GroupBy(c => SearchText.Fold(c.Name))
                    .Select(g => new ShopColorOption(g.First().Name, g.Select(c => c.Hex).FirstOrDefault(hex => hex is not null)))
                    .OrderBy(c => c.Name, StringComparer.CurrentCulture),
            ],
            [
                .. compositions.SelectMany(FabricMaterials.Of).DistinctBy(SearchText.Fold)
                    .Order(StringComparer.CurrentCulture),
            ]);
    }

    /// <param name="filter">Which products.</param>
    /// <param name="sort">The order.</param>
    /// <param name="page">Counted from 1.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<ShopProductCards> ListProductsAsync(
        ShopCatalogFilter filter, ShopProductSort sort, int page, CancellationToken ct)
    {
        var products = await FilteredAsync(filter, ct);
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

    private IQueryable<ShopProduct> InCategory(Guid? categoryId) =>
        categoryId is { } category ? Products.Where(p => p.CategoryId == category) : Products;

    private async Task<IQueryable<ShopProduct>> FilteredAsync(ShopCatalogFilter filter, CancellationToken ct)
    {
        var all = InCategory(filter.CategoryId);
        var products = all;
        foreach (var word in SearchText.Words(filter.Search))
        {
            // As SearchText.Fold does it; the names are stored in the normal form already.
            products = products.Where(p => EF.Functions.Collate(p.Name, BinaryCollation)
                .Replace(" ", "").Replace("\u00A0", "").Replace("\u200C", "").Replace("\u0640", "").Replace("-", "")
                .Replace("\u0622", "\u0627").Replace("\u0623", "\u0627").Replace("\u0625", "\u0627")
                .Replace("\u0624", "\u0648").Replace("\u0626", "\u06CC")
                .Replace("\u0629", "\u0647").Replace("\u06C0", "\u0647")
                .ToLower().Contains(word));
        }

        if (filter.MinPriceToman is { } min)
        {
            var rial = InRial(min);
            products = products.Where(p => p.UnitPriceRial >= rial);
        }

        if (filter.MaxPriceToman is { } max)
        {
            var rial = InRial(max);
            products = products.Where(p => p.UnitPriceRial <= rial);
        }

        if (filter.Materials.Count > 0)
        {
            var wanted = filter.Materials.Select(SearchText.Fold).ToHashSet();
            var compositions = (await CompositionsAsync(all, ct))
                .Where(c => FabricMaterials.Of(c).Any(m => wanted.Contains(SearchText.Fold(m)))).ToList();
            products = products.Where(p => compositions.Contains(p.Composition!));
        }

        if (filter.Colors.Count > 0)
        {
            var wanted = filter.Colors.Select(SearchText.Fold).ToHashSet();
            var colors = (await ColorsAsync(all, ct)).Select(c => c.Name).Where(c => wanted.Contains(SearchText.Fold(c))).ToList();
            products = products.Where(p => p.Variants.Any(v =>
                v.IsActive && colors.Contains(v.ColorName!) && (!filter.OnlyAvailable || v.StockQuantity >= p.MinQuantity)));
        }
        else if (filter.OnlyAvailable)
        {
            products = Available(products);
        }

        return products;
    }

    private static IQueryable<ShopProduct> Available(IQueryable<ShopProduct> products) =>
        products.Where(p => p.Variants.Any(v => v.IsActive && v.StockQuantity >= p.MinQuantity));

    private static async Task<List<ProductRow>> HomeRowsAsync(IQueryable<ShopProduct> products, CancellationToken ct)
    {
        var rows = await Rows(Sorted(products, ShopProductSort.Newest).Take(HomeCount)).ToListAsync(ct);
        return rows.Count < HomeRow ? rows : rows[..(rows.Count - (rows.Count % HomeRow))];
    }

    private static decimal InRial(decimal toman) =>
        Math.Min(toman, ShopProductValidator.MaxPriceToman) * ShopProductValidator.RialPerToman;

    private static Task<List<ColorRow>> ColorsAsync(IQueryable<ShopProduct> products, CancellationToken ct) =>
        products.SelectMany(p => p.Variants)
            .Where(v => v.IsActive && v.ColorName != null)
            .GroupBy(v => v.ColorName!)
            .OrderBy(g => g.Key)
            .Select(g => new ColorRow(g.Key, g.Max(v => v.ColorHex)))
            .ToListAsync(ct);

    private static Task<List<string>> CompositionsAsync(IQueryable<ShopProduct> products, CancellationToken ct) =>
        products.Where(p => p.Composition != null).Select(p => p.Composition!).Distinct().Order().ToListAsync(ct);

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
            p.Id,
            p.Name,
            p.Slug,
            p.UnitPriceRial,
            p.SaleUnit,
            p.Variants.Any(v => v.IsActive && v.StockQuantity >= p.MinQuantity),
            p.Images.Where(i => i.IsCover).Select(i => (Guid?)i.MediaAssetId).FirstOrDefault(),
            p.Variants.Where(v => v.IsActive && v.ColorName != null).OrderBy(v => v.SortOrder).Select(v => v.ColorHex).ToList()));

    /// <summary>Read once: the menu and the page itself both need them.</summary>
    private async Task<List<CategoryRow>> CategoryRowsAsync(CancellationToken ct) =>
        _categories ??= await Categories.OrderBy(c => c.SortOrder).ThenBy(c => c.Id)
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
            Image(images, r.ImageId),
            r.Colors.Count,
            [.. r.Colors.OfType<string>().Take(CardColors)])),
    ];

    private sealed record ColorRow(string Name, string? Hex);

    private sealed record CategoryRow(string Name, string Slug, Guid? ImageId);

    private sealed record ProductRow(
        Guid Id,
        string Name,
        string Slug,
        decimal UnitPriceRial,
        SaleUnit SaleUnit,
        bool IsAvailable,
        Guid? ImageId,
        List<string?> Colors);
}
