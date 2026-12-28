using Microsoft.EntityFrameworkCore;
using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Persistence;
using Orak.Persistence;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// What visitors see of the catalogue: published products in published categories (SHOP.md §3). Every method takes the
/// same number of queries, however many products there are.
/// </summary>
public sealed class ShopCatalogReader(OrakDbContext db, IMediaReader media, DiscountReader discounts, ReviewReader reviews, ITenantCache cache, TenantModules modules)
{
    public const int PageSize = 24;
    private const int HomeCount = 8;

    /// <summary>The products of the home page fill whole rows, of four or of two.</summary>
    private const int HomeRow = 4;

    /// <summary>The colours a card shows; it only counts the rest.</summary>
    private const int CardColors = 5;
    private const int RelatedCount = 4;

    private const int HomeUsages = 8;

    private readonly Dictionary<Guid, IReadOnlyList<TextRow>> _texts = [];
    private readonly Dictionary<Guid, IReadOnlyList<ColorRow>> _colors = [];
    private readonly Dictionary<Guid, IReadOnlyList<string>> _sizes = [];
    private IReadOnlyList<CategoryRow>? _categories;

    private bool HasSizes => modules.Has(VerticalModule.Clothing);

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
        var live = await discounts.ShownAsync(ct);
        var onSale = await RowsAsync(
            [.. (await PricedAsync(Sorted(available, ShopProductSort.Newest), live, ct)).Where(p => p.Price.IsOnSale).Take(HomeRow).Select(p => p.Id)], ct);
        var saleIds = onSale.Select(p => p.Id).ToList();
        var featured = await HomeRowsAsync(available.Where(p => p.IsFeatured && !saleIds.Contains(p.Id)), ct);
        var shown = featured.Concat(onSale).Select(p => p.Id).ToList();
        var newest = await HomeRowsAsync(available.Where(p => !shown.Contains(p.Id)), ct);
        if (shown.Count + newest.Count == 0 && !await Products.AnyAsync(ct))
        {
            return null;
        }

        var ratings = await reviews.RatingsAsync(ct);
        var images = await FindImagesAsync(
            [hero?.HeroMediaId, .. categories.Select(c => c.ImageId), .. onSale.Concat(featured).Concat(newest).Select(p => p.ImageId)], ct);
        return new ShopHome(
            hero?.HeroTitle,
            hero?.HeroText,
            Image(images, hero?.HeroMediaId),
            Cards(categories, images),
            Cards(onSale, images, live, ratings),
            Cards(featured, images, live, ratings),
            Cards(newest, images, live, ratings),
            Frequent(await cache.GetOrReadAsync("texts-available", token => TextsAsync(available, token), ct), r => FabricUsages.Of(r.UsageText), atLeast: 2).Take(HomeUsages).ToList(),
            await SizesAsync(null, ct));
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

    /// <summary>What the products of a category, or all when it is null, can be filtered by.</summary>
    public async Task<ShopCatalogOptions> ListOptionsAsync(Guid? categoryId, CancellationToken ct)
    {
        var colors = await ColorsAsync(categoryId, ct);
        var texts = await TextsAsync(categoryId, ct);
        return new ShopCatalogOptions(
            [
                .. colors.GroupBy(c => (c.Family, Name: c.Family is null ? SearchText.Fold(c.Name) : null))
                    .OrderByDescending(g => g.Sum(c => c.Count)).ThenBy(g => g.Key.Family).ThenBy(g => g.Key.Name)
                    .Select(g => new ShopColorOption(g.Key.Family, g.Key.Family is null ? g.First().Name : null)),
            ],
            [.. Frequent(texts.Where(r => r.SaleUnit == SaleUnit.Metre || HasSizes), r => FabricMaterials.Of(r.Composition))],
            [.. Frequent(texts, r => FabricUsages.Of(r.UsageText))],
            await SizesAsync(categoryId, ct));
    }

    /// <param name="filter">Which products.</param>
    /// <param name="sort">The order.</param>
    /// <param name="page">Counted from 1.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<ShopProductCards> ListProductsAsync(
        ShopCatalogFilter filter, ShopProductSort sort, int page, CancellationToken ct)
    {
        var live = await discounts.ShownAsync(ct);
        var skip = (Math.Max(page, 1) - 1L) * PageSize;
        var words = sort == ShopProductSort.Newest ? SearchText.Words(filter.Search) : [];
        var isByPrice = filter.MinPriceToman is not null || filter.MaxPriceToman is not null
            || sort is ShopProductSort.PriceAscending or ShopProductSort.PriceDescending;
        int total;
        List<ProductRow> rows;
        if (filter.OnlyOnSale || (isByPrice && live.Any(r => r.Kind == DiscountKind.ProductSale)))
        {
            // The database knows no price with a discount.
            var products = await FilteredAsync(filter with { MinPriceToman = null, MaxPriceToman = null }, ct);
            var priced = (await PricedAsync(Sorted(products, sort, words), live, ct))
                .Where(p => (!filter.OnlyOnSale || p.Price.IsOnSale)
                    && !(p.Price.Toman < filter.MinPriceToman) && !(p.Price.Toman > filter.MaxPriceToman));
            var ids = (sort switch
            {
                ShopProductSort.PriceAscending => priced.OrderBy(p => p.Price.Toman),
                ShopProductSort.PriceDescending => priced.OrderByDescending(p => p.Price.Toman),
                _ => priced,
            }).Select(p => p.Id).ToList();
            total = ids.Count;
            rows = skip >= total ? [] : await RowsAsync([.. ids.Skip((int)skip).Take(PageSize)], ct);
        }
        else
        {
            var products = await FilteredAsync(filter, ct);
            total = await products.CountAsync(ct);
            rows = skip >= total ? [] : await Rows(Sorted(products, sort, words).Skip((int)skip).Take(PageSize)).ToListAsync(ct);
        }

        var images = await FindImagesAsync(rows.Select(r => r.ImageId), ct);
        return new ShopProductCards(Cards(rows, images, live, await reviews.RatingsAsync(ct)), total);
    }

    /// <returns>Those that visitors can see, in the order of the ids.</returns>
    public async Task<IReadOnlyList<ShopProductCard>> ListProductsAsync(IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        var rows = await RowsAsync(ids, ct);
        return rows.Count == 0
            ? []
            : Cards(rows, await FindImagesAsync(rows.Select(r => r.ImageId), ct), await discounts.ShownAsync(ct), await reviews.RatingsAsync(ct));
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
        var matches = HasSizes ? await MatchRowsAsync(product.Id, ct) : [];
        var sewing = HasSizes
            ? await db.Set<ShopSettings>().Select(s => new { s.DepositPercent, s.OffersStockAlerts }).SingleOrDefaultAsync(ct)
            : null;

        var live = await discounts.ShownAsync(ct);
        var ratings = await reviews.RatingsAsync(ct);
        var images = await FindImagesAsync(
            [.. gallery, .. variants.Select(v => v.ImageMediaId), .. related.Concat(matches).Select(r => r.ImageId)], ct);
        return new ShopProductDetails(
            product.Id,
            product.Name,
            product.Slug,
            found.Name,
            found.Slug,
            product.ShortDescription,
            product.DescriptionHtml,
            product.SaleUnit,
            PriceOf(product.UnitPriceRial, product.Id, product.CategoryId, product.SaleUnit, live),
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
                    v.SizeName,
                    v.ColorHex,
                    SaleQuantity.Available(v.StockQuantity, product.MinQuantity, product.QuantityStep),
                    Image(images, v.ImageMediaId))),
            ],
            Cards(related, images, live, ratings),
            ratings.TryGetValue(product.Id, out var rating) ? rating : null,
            HasSizes
                ? new ShopGarmentDetails(
                    await ChartAsync(product.SizeChartId, ct),
                    product.Fit,
                    product.Stretch,
                    product.Sheerness,
                    product.ModelHeightCm,
                    product.ModelSize,
                    MeasureValues.In(product.AskedMeasures),
                    product.PreparationDays,
                    product.SewingExtraRial is { } extra
                        ? PriceOf(product.UnitPriceRial + extra, product.Id, product.CategoryId, product.SaleUnit, live)
                        : null,
                    sewing?.DepositPercent,
                    sewing?.OffersStockAlerts ?? true,
                    Cards(matches, images, live, ratings))
                : null);
    }

    /// <returns>Of the product that has a colour or size; null when visitors cannot see it.</returns>
    public Task<string?> FindSlugAsync(Guid variantId, CancellationToken ct) =>
        Products.Where(p => p.Variants.Any(v => v.Id == variantId && v.IsActive)).Select(p => p.Slug).SingleOrDefaultAsync(ct);

    private async Task<List<ProductRow>> MatchRowsAsync(Guid productId, CancellationToken ct)
    {
        var ids = await db.Set<ShopProductMatch>().Where(m => m.ProductId == productId)
            .OrderBy(m => m.SortOrder).Select(m => m.MatchedProductId).ToListAsync(ct);
        return await RowsAsync(ids, ct);
    }

    private async Task<ShopSizeChart?> ChartAsync(Guid? id, CancellationToken ct) =>
        id is not null && await db.Set<SizeChart>().AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct) is { } chart
            ? new ShopSizeChart(chart.Name, chart.Kind, chart.Note, SizeChartRow.ListFrom(chart.RowsJson))
            : null;

    internal static IQueryable<ShopCategory> PublishedCategories(OrakDbContext db) =>
        db.Set<ShopCategory>().AsNoTracking().Where(c => c.Status == PublishStatus.Published);

    private IQueryable<ShopProduct> InCategory(Guid? categoryId) =>
        categoryId is { } category ? Products.Where(p => p.CategoryId == category) : Products;

    private async Task<IQueryable<ShopProduct>> FilteredAsync(ShopCatalogFilter filter, CancellationToken ct)
    {
        var products = InCategory(filter.CategoryId);
        foreach (var word in SearchText.Words(filter.Search))
        {
            products = await WithWordAsync(products, word, filter.CategoryId, ct);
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
            var wanted = Folded(filter.Materials);
            var compositions = (await TextsAsync(filter.CategoryId, ct)).Select(r => r.Composition).Distinct()
                .Where(c => FabricMaterials.Of(c).Any(m => wanted.Contains(SearchText.Fold(m)))).ToList();
            products = products.Where(p => compositions.Contains(p.Composition));
        }

        if (filter.Usages.Count > 0)
        {
            var wanted = Folded(filter.Usages);
            var usages = (await TextsAsync(filter.CategoryId, ct)).Select(r => r.UsageText).Distinct()
                .Where(t => FabricUsages.Of(t).Any(u => wanted.Contains(SearchText.Fold(u)))).ToList();
            products = products.Where(p => usages.Contains(p.UsageText));
        }

        if (filter.Sizes.Count > 0 && HasSizes)
        {
            // The colour has to be there in that size, so both are asked at once.
            var sizes = filter.Sizes.Select(SizeNames.Normalize).ToList();
            var colors = filter.Colors.Count > 0 ? await ColorNamesAsync(filter, ct) : null;
            products = products.Where(p => p.Variants.Any(v =>
                v.IsActive && sizes.Contains(v.SizeName!) && v.StockQuantity >= p.MinQuantity && (colors == null || colors.Contains(v.ColorName!))));
        }
        else if (filter.Colors.Count > 0)
        {
            var colors = await ColorNamesAsync(filter, ct);
            products = products.Where(p => p.Variants.Any(v =>
                v.IsActive && colors.Contains(v.ColorName!) && (!filter.OnlyAvailable || v.StockQuantity >= p.MinQuantity)));
        }
        else if (filter.OnlyAvailable)
        {
            products = Available(products);
        }

        return products;
    }

    /// <returns>As they are stored.</returns>
    private async Task<List<string>> ColorNamesAsync(ShopCatalogFilter filter, CancellationToken ct)
    {
        var wanted = Folded(filter.Colors);
        return [.. (await ColorsAsync(filter.CategoryId, ct))
            .Where(c => wanted.Contains(SearchText.Fold(c.Name)) || (c.Family is { } family && wanted.Contains(SearchText.Fold($"{family}"))))
            .Select(c => c.Name)];
    }

    private static IQueryable<ShopProduct> Available(IQueryable<ShopProduct> products) =>
        products.Where(p => p.Variants.Any(v => v.IsActive && v.StockQuantity >= p.MinQuantity));

    private async Task<List<ProductRow>> HomeRowsAsync(IQueryable<ShopProduct> products, CancellationToken ct)
    {
        var rows = await Rows(Sorted(products, ShopProductSort.Newest).Take(HomeCount)).ToListAsync(ct);
        return rows.Count < HomeRow ? rows : rows[..(rows.Count - (rows.Count % HomeRow))];
    }

    /// <returns>All of them in their order, with the prices of now; none while no product can be on sale.</returns>
    private static async Task<IReadOnlyList<(Guid Id, ProductPrice Price)>> PricedAsync(
        IQueryable<ShopProduct> products, IReadOnlyList<DiscountRule> live, CancellationToken ct)
    {
        if (!live.Any(r => r.Kind == DiscountKind.ProductSale))
        {
            return [];
        }

        return [.. (await products.Select(p => new { p.Id, p.CategoryId, p.SaleUnit, p.UnitPriceRial }).ToListAsync(ct))
            .Select(p => (p.Id, PriceOf(p.UnitPriceRial, p.Id, p.CategoryId, p.SaleUnit, live)))];
    }

    private static ProductPrice PriceOf(
        decimal priceRial, Guid productId, Guid categoryId, SaleUnit unit, IReadOnlyList<DiscountRule> live) =>
        DiscountMath.PriceOf(priceRial / ShopProductValidator.RialPerToman, productId, categoryId, unit, live);

    /// <returns>In the order of the ids.</returns>
    private async Task<List<ProductRow>> RowsAsync(IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var rows = await Rows(Products.Where(p => ids.Contains(p.Id))).ToDictionaryAsync(r => r.Id, ct);
        return [.. ids.Select(rows.GetValueOrDefault).OfType<ProductRow>()];
    }

    private static decimal InRial(decimal toman) =>
        Math.Min(toman, ShopProductValidator.MaxPriceToman) * ShopProductValidator.RialPerToman;

    private static HashSet<string> Folded(IEnumerable<string> choices) => [.. choices.Select(SearchText.Fold)];

    /// <summary>
    /// The products that have a word of a search somewhere a buyer can read it. The name is compared by the database;
    /// of the other texts there are far fewer than products, so they are compared here, with the same rules.
    /// </summary>
    private async Task<IQueryable<ShopProduct>> WithWordAsync(
        IQueryable<ShopProduct> products, string word, Guid? categoryId, CancellationToken ct)
    {
        bool Has(string? text) => SearchText.Fold(text).Contains(word, StringComparison.Ordinal);
        var texts = await TextsAsync(categoryId, ct);
        var compositions = texts.Select(r => r.Composition).Distinct().Where(Has).ToList();
        var usages = texts.Select(r => r.UsageText).Distinct().Where(Has).ToList();
        var colors = (await ColorsAsync(categoryId, ct)).Select(c => c.Name).Where(Has).ToList();
        var categories = (await CategoryRowsAsync(ct)).Where(c => Has(c.Name)).Select(c => c.Id).ToList();
        var named = Named([word]);
        return products.Where(p => named.Any(n => n.Id == p.Id)
            || compositions.Contains(p.Composition)
            || usages.Contains(p.UsageText)
            || categories.Contains(p.CategoryId)
            || p.Variants.Any(v => v.IsActive && colors.Contains(v.ColorName!)));
    }

    /// <summary>Products with all the words in the name, as <see cref="SearchText.Fold"/> spells it; it is stored in the normal form already.</summary>
    private IQueryable<ShopProduct> Named(IReadOnlyList<string> words) =>
        words.Aggregate(db.Set<ShopProduct>().AsQueryable(), (products, word) => products.Where(p => EF.Functions.Collate(p.Name, Collations.Binary)
            .Replace(" ", "").Replace("\u00A0", "").Replace("\u200C", "").Replace("\u0640", "").Replace("-", "")
            .Replace("\u0622", "\u0627").Replace("\u0623", "\u0627").Replace("\u0625", "\u0627")
            .Replace("\u0624", "\u0648").Replace("\u0626", "\u06CC")
            .Replace("\u0629", "\u0647").Replace("\u06C0", "\u0647")
            .ToLower().Contains(word)));

    /// <summary>What the texts name, without different spellings of the same, the most frequent first.</summary>
    private static IEnumerable<string> Frequent(
        IEnumerable<TextRow> texts, Func<TextRow, IEnumerable<string>> read, int atLeast = 1) =>
        texts.SelectMany(r => read(r).DistinctBy(SearchText.Fold).Select(name => (Name: name, r.Count)))
            .GroupBy(x => SearchText.Fold(x.Name))
            .Select(g => (g.First().Name, Count: g.Sum(x => x.Count)))
            .Where(x => x.Count >= atLeast)
            .OrderByDescending(x => x.Count).ThenBy(x => x.Name, StringComparer.CurrentCulture)
            .Select(x => x.Name);

    /// <summary>The form and the filter itself both need them, so they are read once; so are the texts.</summary>
    private async Task<IReadOnlyList<ColorRow>> ColorsAsync(Guid? categoryId, CancellationToken ct)
    {
        if (!_colors.TryGetValue(categoryId ?? Guid.Empty, out var colors))
        {
            colors = await cache.GetOrReadAsync($"colors:{categoryId:N}", token => ReadColorsAsync(categoryId, token), ct);
            _colors[categoryId ?? Guid.Empty] = colors;
        }

        return colors;
    }

    private async Task<List<ColorRow>> ReadColorsAsync(Guid? categoryId, CancellationToken ct)
    {
        var rows = await InCategory(categoryId).SelectMany(p => p.Variants)
            .Where(v => v.IsActive && v.ColorName != null)
            .GroupBy(v => v.ColorName!)
            .OrderBy(g => g.Key)
            .Select(g => new { Name = g.Key, Hex = g.Max(v => v.ColorHex), Count = g.Count() })
            .ToListAsync(ct);

        // The same colour can be spelled in more than one way, and not every spelling has a code.
        var codes = rows.Where(r => r.Hex != null).GroupBy(r => SearchText.Fold(r.Name)).ToDictionary(g => g.Key, g => g.First().Hex);
        return [.. rows.Select(r => new ColorRow(r.Name, ColorFamilies.Of(codes.GetValueOrDefault(SearchText.Fold(r.Name))), r.Count))];
    }

    /// <returns>From the smallest; sewing to measure is no size to look for.</returns>
    private async Task<IReadOnlyList<string>> SizesAsync(Guid? categoryId, CancellationToken ct)
    {
        if (!HasSizes)
        {
            return [];
        }

        if (!_sizes.TryGetValue(categoryId ?? Guid.Empty, out var sizes))
        {
            sizes = SizeNames.Sort(await cache.GetOrReadAsync(
                $"sizes:{categoryId:N}",
                token => InCategory(categoryId)
                    .SelectMany(p => p.Variants.Where(v => v.IsActive && v.StockQuantity >= p.MinQuantity && v.SizeName != null).Select(v => v.SizeName!))
                    .Where(name => name != SizeNames.MadeToMeasure)
                    .Distinct().ToListAsync(token),
                ct));
            _sizes[categoryId ?? Guid.Empty] = sizes;
        }

        return sizes;
    }

    private async Task<IReadOnlyList<TextRow>> TextsAsync(Guid? categoryId, CancellationToken ct)
    {
        if (!_texts.TryGetValue(categoryId ?? Guid.Empty, out var texts))
        {
            texts = await cache.GetOrReadAsync($"texts:{categoryId:N}", token => TextsAsync(InCategory(categoryId), token), ct);
            _texts[categoryId ?? Guid.Empty] = texts;
        }

        return texts;
    }

    private static Task<List<TextRow>> TextsAsync(IQueryable<ShopProduct> products, CancellationToken ct) =>
        products.Where(p => p.Composition != null || p.UsageText != null)
            .GroupBy(p => new { p.Composition, p.UsageText, p.SaleUnit })
            .Select(g => new TextRow(g.Key.Composition, g.Key.UsageText, g.Key.SaleUnit, g.Count()))
            .ToListAsync(ct);

    /// <param name="products">What to sort.</param>
    /// <param name="sort">The order.</param>
    /// <param name="words">Of a search: products with all of them in the name come first.</param>
    private IQueryable<ShopProduct> Sorted(
        IQueryable<ShopProduct> products, ShopProductSort sort, IReadOnlyList<string>? words = null)
    {
        var named = words is { Count: > 0 } ? Named(words) : null;
        var sorted = sort switch
        {
            _ when named is not null =>
                products.OrderByDescending(p => named.Any(n => n.Id == p.Id)).ThenByDescending(p => p.CreatedAt),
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
            p.CategoryId,
            p.UnitPriceRial,
            p.SaleUnit,
            p.Variants.Any(v => v.IsActive && v.StockQuantity >= p.MinQuantity),
            p.Images.Where(i => i.IsCover).Select(i => (Guid?)i.MediaAssetId).FirstOrDefault(),
            p.Variants.Where(v => v.IsActive && (v.ColorName != null || v.SizeName != null)).OrderBy(v => v.SortOrder)
                .Select(v => new VariantRow(v.ColorName, v.ColorHex, v.SizeName, v.StockQuantity >= p.MinQuantity)).ToList()));

    /// <summary>Read once: the menu and the page itself both need them.</summary>
    private async Task<IReadOnlyList<CategoryRow>> CategoryRowsAsync(CancellationToken ct) =>
        _categories ??= await cache.GetOrReadAsync(
            "categories",
            token => Categories.OrderBy(c => c.SortOrder).ThenBy(c => c.Id)
                .Select(c => new CategoryRow(c.Id, c.Name, c.Slug, c.ImageMediaId)).ToListAsync(token),
            ct);

    private Task<IReadOnlyDictionary<Guid, MediaImage>> FindImagesAsync(IEnumerable<Guid?> ids, CancellationToken ct) =>
        media.FindAsync([.. ids.OfType<Guid>().Distinct()], ct);

    private static MediaImage? Image(IReadOnlyDictionary<Guid, MediaImage> images, Guid? id) =>
        id is { } value ? images.GetValueOrDefault(value) : null;

    private static List<ShopCategoryCard> Cards(IReadOnlyList<CategoryRow> rows, IReadOnlyDictionary<Guid, MediaImage> images) =>
        [.. rows.Select(r => new ShopCategoryCard(r.Name, r.Slug, Image(images, r.ImageId)))];

    private static List<ShopProductCard> Cards(
        List<ProductRow> rows,
        IReadOnlyDictionary<Guid, MediaImage> images,
        IReadOnlyList<DiscountRule> live,
        IReadOnlyDictionary<Guid, ProductRating> ratings) =>
    [
        .. from r in rows
           let colors = r.Variants.Where(v => v.ColorName != null).DistinctBy(v => v.ColorName, StringComparer.OrdinalIgnoreCase).ToList()
           select new ShopProductCard(
            r.Id,
            r.Name,
            r.Slug,
            PriceOf(r.UnitPriceRial, r.Id, r.CategoryId, r.SaleUnit, live),
            r.SaleUnit,
            r.IsAvailable,
            Image(images, r.ImageId),
            colors.Count,
            [.. colors.Select(c => c.ColorHex).OfType<string>().Take(CardColors)],
            SizesOf([.. r.Variants.Where(v => v.IsAvailable).Select(v => v.SizeName).OfType<string>().Distinct()]),
            ratings.GetValueOrDefault(r.Id)),
    ];

    /// <summary>Sewing to measure is only told where there is nothing ready to wear.</summary>
    private static IReadOnlyList<string> SizesOf(IReadOnlyList<string> offered) =>
        offered is [SizeNames.MadeToMeasure] ? offered : SizeNames.Sort(offered.Where(name => name != SizeNames.MadeToMeasure));

    private sealed record ColorRow(string Name, ColorFamily? Family, int Count);

    private sealed record TextRow(string? Composition, string? UsageText, SaleUnit SaleUnit, int Count);

    private sealed record CategoryRow(Guid Id, string Name, string Slug, Guid? ImageId);

    private sealed record ProductRow(
        Guid Id,
        string Name,
        string Slug,
        Guid CategoryId,
        decimal UnitPriceRial,
        SaleUnit SaleUnit,
        bool IsAvailable,
        Guid? ImageId,
        List<VariantRow> Variants);

    private sealed record VariantRow(string? ColorName, string? ColorHex, string? SizeName, bool IsAvailable);
}
