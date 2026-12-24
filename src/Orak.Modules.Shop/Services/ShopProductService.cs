using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Orak.Modules.Content.Services;
using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Shop.Services;

/// <summary>The products of the shop, as its staff edits them (SHOP.md §5).</summary>
public sealed class ShopProductService(
    OrakDbContext db,
    IPermissionGuard guard,
    IAuditService audit,
    IMediaReader media,
    IMediaUsageWriter mediaUsage,
    Redirects redirects,
    ICacheInvalidationPublisher cache,
    TenantModules modules)
{
    public const int PageSize = 25;

    /// <summary>Whether the products of the shop come in sizes.</summary>
    private bool HasSizes => modules.Has(VerticalModule.Clothing);

    /// <summary>
    /// Key in the details of a validation error: the property that caused it, or <see cref="VariantField"/>.
    /// </summary>
    public const string ErrorField = ShopErrors.Field;

    /// <summary>How an error names a property of the variant at an index of the form.</summary>
    public static string VariantField(int index, string property) => ShopProductValidator.VariantField(index, property);

    /// <param name="filter">What to show.</param>
    /// <param name="page">Counted from 1.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>Products of any status, the newest first.</returns>
    public async Task<Result<ShopProductPage>> ListAsync(ShopProductFilter filter, int page, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<ShopProductPage>(denied.Error!);
        }

        var products = Filtered(filter);
        var total = await products.CountAsync(ct);
        var skip = (Math.Max(page, 1) - 1L) * PageSize;
        if (skip >= total)
        {
            return Result.Success(new ShopProductPage([], total));
        }

        var items = await products
            .OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id)
            .Skip((int)skip).Take(PageSize)
            .Select(p => new ShopProductItem(
                p.Id,
                p.Name,
                db.Set<ShopCategory>().Where(c => c.Id == p.CategoryId).Select(c => c.Name).First(),
                p.Status,
                p.UnitPriceRial / ShopProductValidator.RialPerToman,
                p.SaleUnit,
                p.Variants.Where(v => v.IsActive).Sum(v => v.StockQuantity),
                p.Images.Where(i => i.IsCover).Select(i => (Guid?)i.MediaAssetId).FirstOrDefault()))
            .ToListAsync(ct);
        return Result.Success(new ShopProductPage(items, total));
    }

    /// <returns>How many products <see cref="ListAsync"/> would list.</returns>
    public async Task<Result<int>> CountAsync(ShopProductFilter filter, CancellationToken ct) =>
        guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied
            ? Result.Failure<int>(denied.Error!)
            : Result.Success(await Filtered(filter).CountAsync(ct));

    private IQueryable<ShopProduct> Filtered(ShopProductFilter filter)
    {
        var products = db.Set<ShopProduct>().AsNoTracking();
        if (filter.CategoryId is { } category)
        {
            products = products.Where(p => p.CategoryId == category);
        }

        if (filter.Status is { } status)
        {
            products = products.Where(p => p.Status == status);
        }

        if (filter.OnlySoldOut)
        {
            products = products.Where(p => !p.Variants.Any(v => v.IsActive && v.StockQuantity > 0));
        }

        var search = PersianText.Normalize(filter.Search);
        if (search.Length > 0)
        {
            products = products.Where(p => p.Name.Contains(search));
        }

        return products;
    }

    public async Task<Result<ShopProductInput>> GetAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<ShopProductInput>(denied.Error!);
        }

        var product = await db.Set<ShopProduct>().AsNoTracking()
            .Include(p => p.Variants)
            .Include(p => p.Images)
            .Include(p => p.Matches)
            .AsSplitQuery()
            .SingleOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
        {
            return Result.Failure<ShopProductInput>(ShopErrors.ProductNotFound);
        }

        var input = ToInput(product, HasSizes);
        if (input.MatchIds.Count > 0)
        {
            // One that cannot be chosen any more could not be taken away either.
            var offered = await MatchChoices(id).Where(p => input.MatchIds.Contains(p.Id)).Select(p => p.Id).ToListAsync(ct);
            input.MatchIds.RemoveAll(match => !offered.Contains(match));
        }

        return Result.Success(input);
    }

    /// <param name="exceptId">Itself; null for a new product.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The products that can be worn with one, by name.</returns>
    public async Task<Result<IReadOnlyList<DiscountChoice>>> ListMatchChoicesAsync(Guid? exceptId, CancellationToken ct) =>
        guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied
            ? Result.Failure<IReadOnlyList<DiscountChoice>>(denied.Error!)
            : Result.Success<IReadOnlyList<DiscountChoice>>(await MatchChoices(exceptId)
                .OrderBy(p => p.Name).Select(p => new DiscountChoice(p.Id, p.Name)).ToListAsync(ct));

    private IQueryable<ShopProduct> MatchChoices(Guid? exceptId) =>
        db.Set<ShopProduct>().Where(p => p.Status != PublishStatus.Archived && p.Id != exceptId);

    /// <returns>
    /// The form of a new product that is like this one, a draft without stock. Nothing is stored before the form is.
    /// </returns>
    public async Task<Result<ShopProductInput>> GetCopyAsync(Guid id, CancellationToken ct)
    {
        var product = await GetAsync(id, ct);
        if (!product.IsSuccess)
        {
            return product;
        }

        // The address and the words for search engines belong to one product alone.
        var copy = product.Value;
        (copy.Version, copy.Slug, copy.SeoTitle, copy.SeoDescription) = (null, null, null, null);
        (copy.Status, copy.IsFeatured) = (PublishStatus.Draft, false);
        foreach (var variant in copy.Variants)
        {
            (variant.Id, variant.Stock, variant.StockSeen) = (null, PersianNumber.Format(0), 0);
        }

        return product;
    }

    /// <returns>The form of a new product, with what is usual in this shop.</returns>
    public ShopProductInput Start() => modules.Lacks(VerticalModule.Fabric)
        ? new() { SaleUnit = SaleUnit.Piece, QuantityStep = PersianNumber.Format(1) }
        : new();

    /// <param name="id">Null for a new product.</param>
    /// <param name="input">The form.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The id of the product.</returns>
    public async Task<Result<Guid>> SaveAsync(Guid? id, ShopProductInput input, CancellationToken ct)
    {
        if (guard.Require(Permission.EditCatalog) is { IsSuccess: false } denied)
        {
            return Result.Failure<Guid>(denied.Error!);
        }

        var validated = ShopProductValidator.Validate(input, hasFabric: !modules.Lacks(VerticalModule.Fabric), hasSizes: HasSizes);
        if (!validated.IsSuccess)
        {
            return Result.Failure<Guid>(validated.Error!);
        }

        var values = validated.Value;
        if (await FindMissingReferenceAsync(id, values, ct) is { } missing)
        {
            return Result.Failure<Guid>(missing);
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        ShopProduct product;
        if (id is null)
        {
            product = new ShopProduct();
            db.Add(product);
        }
        else
        {
            var stored = await db.Set<ShopProduct>()
                .Include(p => p.Variants)
                .Include(p => p.Images)
                .Include(p => p.Matches)
                .AsSplitQuery()
                .SingleOrDefaultAsync(p => p.Id == id, ct);
            if (stored is null)
            {
                return Result.Failure<Guid>(ShopErrors.ProductNotFound);
            }

            if (input.Version is null || !stored.RowVersion.AsSpan().SequenceEqual(input.Version))
            {
                return Result.Failure<Guid>(ShopErrors.ProductConflict);
            }

            product = stored;
        }

        if (await IsSlugTakenAsync(values.Slug, product.Id, ct))
        {
            return Result.Failure<Guid>(ShopErrors.SlugTaken.For(nameof(input.Slug)));
        }

        var revived = HasSizes ? Revive(product, values) : [];
        values = values with { Variants = [.. values.Variants.Select((v, i) => revived.TryGetValue(i, out var old) ? v with { Id = old } : v)] };
        var removed = product.Variants.Select(v => v.Id).Except(values.Variants.Select(v => v.Id).OfType<Guid>()).ToList();
        var ordered = await OrderedOfAsync(removed, ct);
        if (ordered.Count > 0 && !HasSizes)
        {
            return Result.Failure<Guid>(ShopErrors.VariantOrdered);
        }

        // A size that has orders stays for them, out of sight and without stock.
        var retired = product.Variants.Where(v => ordered.Contains(v.Id)).ToList();
        removed.RemoveAll(ordered.Contains);

        var before = id is null ? "-" : product.Status.ToString();
        var priceBefore = product.UnitPriceRial;
        if (id is not null && product.Status != PublishStatus.Draft && product.Slug != values.Slug)
        {
            // Visitors and search engines may know it.
            await redirects.AddMoveAsync(ShopPath.Product + product.Slug, ShopPath.Product + values.Slug, ct);
        }

        var storedVariants = product.Variants.Select(v => v.Id).ToList();
        product.Apply(values);
        if (id is not null)
        {
            // Also when only a variant or an image changes, so that the next save with the old version is refused.
            db.Entry(product).Property(p => p.Name).IsModified = true;
        }

        if (ApplyVariants(product, values.Variants, retired) is not { } variants)
        {
            return Result.Failure<Guid>(ShopErrors.ProductConflict);
        }

        ApplyImages(product, values.ImageIds);
        ApplyMatches(product, values.Garment.MatchIds);
        if (before != product.Status.ToString())
        {
            audit.Record(new AuditEntry(
                "ShopProduct.StatusChanged",
                nameof(ShopProduct),
                product.Id,
                new Dictionary<string, string> { ["name"] = product.Name, ["from"] = before, ["to"] = product.Status.ToString() }));
        }

        if (id is not null && priceBefore != product.UnitPriceRial)
        {
            audit.Record(PriceChanged(product, priceBefore));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await mediaUsage.SetAsync(
            nameof(ShopProduct), product.Id, [.. ImagesOf(values), .. RichText.ImageIds(values.DescriptionHtml)], ct))
        {
            // Those of the gallery and the colours were there a moment ago, so it is most likely one in the text.
            return Result.Failure<Guid>(ShopErrors.ImageNotFound.For(nameof(input.DescriptionHtml)));
        }

        // Before the product, as an order does it: its lines refer to the product after it took the stock.
        await StockReservation.LockAsync(db, storedVariants, ct);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure<Guid>(ShopErrors.ProductConflict);
        }
        catch (DbUpdateException)
        {
            // Somebody else may have taken the slug or deleted the category since that was checked.
            await transaction.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            if (await IsSlugTakenAsync(values.Slug, product.Id, ct))
            {
                return Result.Failure<Guid>(ShopErrors.SlugTaken.For(nameof(input.Slug)));
            }

            if ((await OrderedOfAsync(removed, ct)).Count > 0)
            {
                return Result.Failure<Guid>(ShopErrors.VariantOrdered);
            }

            if (await FindMissingReferenceAsync(id, values, ct) is { } gone)
            {
                return Result.Failure<Guid>(gone);
            }

            throw;
        }

        foreach (var variant in retired)
        {
            await ChangeStockAsync(product, variant, -await StockOfAsync(variant.Id, ct), ct);
        }

        for (var i = 0; i < variants.Count; i++)
        {
            // Nobody saw what a size that was away still had, so what was typed is all of it.
            var change = values.Variants[i].StockChange - (revived.ContainsKey(i) ? await StockOfAsync(variants[i].Id, ct) : 0);
            if (!await ChangeStockAsync(product, variants[i], change, ct))
            {
                return Result.Failure<Guid>(ShopErrors.StockTooLow.For(
                    VariantField(i, nameof(ShopProductVariantInput.Stock))));
            }
        }

        cache.Publish(CacheTags.Pages);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success(product.Id);
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.DeleteCatalog) is { IsSuccess: false } denied)
        {
            return denied;
        }

        db.ChangeTracker.Clear();
        if (await db.Set<ShopProduct>().SingleOrDefaultAsync(p => p.Id == id, ct) is not { } product)
        {
            return Result.Failure(ShopErrors.ProductNotFound);
        }

        if (await IsOrderedAsync(id, ct))
        {
            return Result.Failure(ShopErrors.ProductOrdered);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await mediaUsage.SetAsync(nameof(ShopProduct), id, [], ct);
        await db.Set<ShopProductMatch>().Where(m => m.MatchedProductId == id).ExecuteDeleteAsync(ct);
        var variants = await db.Set<ShopProductVariant>().Where(v => v.ProductId == id).Select(v => v.Id).ToListAsync(ct);
        await StockReservation.LockAsync(db, variants, ct);

        // The database deletes the variants and images with it.
        db.Remove(product);
        audit.Record(new AuditEntry(
            "ShopProduct.Deleted", nameof(ShopProduct), id, new Dictionary<string, string> { ["name"] = product.Name }));
        cache.Publish(CacheTags.Pages);
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(ShopErrors.ProductConflict);
        }
        catch (DbUpdateException)
        {
            // Somebody may have ordered it since that was checked.
            await transaction.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            if (await IsOrderedAsync(id, ct))
            {
                return Result.Failure(ShopErrors.ProductOrdered);
            }

            throw;
        }

        return Result.Success();
    }

    private Task<bool> IsOrderedAsync(Guid productId, CancellationToken ct) =>
        db.Set<OrderLine>().AnyAsync(l => l.ProductId == productId, ct);

    /// <returns>Those that somebody has ordered.</returns>
    private async Task<IReadOnlyList<Guid>> OrderedOfAsync(List<Guid> variantIds, CancellationToken ct) =>
        variantIds.Count == 0
            ? []
            : await db.Set<OrderLine>().Where(l => variantIds.Contains(l.VariantId)).Select(l => l.VariantId).Distinct().ToListAsync(ct);

    /// <summary>The stock now, whatever was read before. The caller holds the lock on it.</summary>
    private Task<decimal> StockOfAsync(Guid variantId, CancellationToken ct) =>
        db.Set<ShopProductVariant>().Where(v => v.Id == variantId).Select(v => v.StockQuantity).SingleAsync(ct);

    /// <summary>Finds what is new in the form but was there before, so that it does not begin a second life.</summary>
    /// <returns>The stored variant for a place in the form.</returns>
    private static Dictionary<int, Guid> Revive(ShopProduct product, ShopProductValues values)
    {
        var away = product.Variants.Where(v => values.Variants.All(w => w.Id != v.Id)).ToList();
        var found = new Dictionary<int, Guid>();
        foreach (var (i, variant) in values.Variants.Index().Where(v => v.Item.Id is null))
        {
            if (away.Find(v => IsSame(v.ColorName, variant.ColorName) && IsSame(v.SizeName, variant.SizeName)) is { } old)
            {
                away.Remove(old);
                found[i] = old.Id;
            }
        }

        return found;

        static bool IsSame(string? one, string? other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);
    }

    internal static AuditEntry PriceChanged(ShopProduct product, decimal fromRial) => new AuditEntry(
        "ShopProduct.PriceChanged",
        nameof(ShopProduct),
        product.Id,
        new Dictionary<string, string>
        {
            ["name"] = product.Name,
            ["fromRial"] = fromRial.ToString("0", CultureInfo.InvariantCulture),
            ["toRial"] = product.UnitPriceRial.ToString("0", CultureInfo.InvariantCulture),
        });

    private static ShopProductInput ToInput(ShopProduct product, bool hasSizes) => new()
    {
        Version = product.RowVersion,
        CategoryId = product.CategoryId,
        Name = product.Name,
        Slug = product.Slug,
        ShortDescription = product.ShortDescription,
        DescriptionHtml = product.DescriptionHtml,
        SaleUnit = product.SaleUnit,
        PriceToman = PersianNumber.Format(product.UnitPriceRial / ShopProductValidator.RialPerToman),
        MinQuantity = PersianNumber.Format(product.MinQuantity),
        QuantityStep = PersianNumber.Format(product.QuantityStep),
        LowStockQuantity = product.LowStockQuantity is { } low ? PersianNumber.Format(low) : null,
        WidthCm = product.WidthCm is { } width ? PersianNumber.Format(width) : null,
        Composition = product.Composition,
        UsageText = product.UsageText,
        CareText = product.CareText,
        SizeChartId = product.SizeChartId,
        Fit = product.Fit,
        Stretch = product.Stretch,
        Sheerness = product.Sheerness,
        ModelHeightCm = product.ModelHeightCm is { } height ? PersianNumber.Format(height) : null,
        ModelSize = product.ModelSize,
        AskedMeasures = [.. MeasureValues.In(product.AskedMeasures)],
        PreparationDays = product.PreparationDays is { } days ? PersianNumber.Format(days) : null,
        SewingExtraToman = product.SewingExtraRial is { } extra ? PersianNumber.Format(extra / ShopProductValidator.RialPerToman) : null,
        MatchIds = [.. product.Matches.OrderBy(m => m.SortOrder).Select(m => m.MatchedProductId)],
        IsFeatured = product.IsFeatured,
        Status = product.Status,
        SortOrder = PersianNumber.Format(product.SortOrder),
        SeoTitle = product.SeoTitle,
        SeoDescription = product.SeoDescription,
        Variants =
        [
            .. product.Variants.Where(v => v.IsActive || !hasSizes).OrderBy(v => v.SortOrder).Select(v => new ShopProductVariantInput
            {
                Id = v.Id,
                ColorName = v.ColorName,
                SizeName = v.SizeName,
                ColorHex = v.ColorHex,
                ImageMediaId = v.ImageMediaId,
                Stock = PersianNumber.Format(v.StockQuantity),
                StockSeen = v.StockQuantity,
                IsActive = v.IsActive,
            }),
        ],
        ImageIds = [.. product.Images.OrderBy(i => i.SortOrder).Select(i => i.MediaAssetId)],
    };

    /// <returns>The variants in the order of the form, or null when the form has one that is not stored.</returns>
    private List<ShopProductVariant>? ApplyVariants(
        ShopProduct product, IReadOnlyList<ShopProductVariantValues> wanted, IReadOnlyCollection<ShopProductVariant> retired)
    {
        var stored = product.Variants.ToDictionary(v => v.Id);
        var variants = new List<ShopProductVariant>();
        for (var i = 0; i < wanted.Count; i++)
        {
            ShopProductVariant? variant;
            if (wanted[i].Id is not { } id)
            {
                variant = new ShopProductVariant();
                product.Variants.Add(variant);
                db.Entry(variant).State = EntityState.Added;
            }
            else if (!stored.Remove(id, out variant))
            {
                return null;
            }

            variant.Apply(wanted[i], i + 1);
            variants.Add(variant);
        }

        foreach (var variant in retired)
        {
            stored.Remove(variant.Id);
            if (variant.IsActive)
            {
                variant.Retire();
                RecordGone(variant);
            }
        }

        foreach (var removed in stored.Values)
        {
            db.Remove(removed);
            RecordGone(removed);
        }

        return variants;

        void RecordGone(ShopProductVariant variant) => audit.Record(new AuditEntry(
            "ShopProductVariant.Deleted",
            nameof(ShopProductVariant),
            variant.Id,
            new Dictionary<string, string> { ["name"] = NameOf(product, variant) }));
    }

    /// <summary>As with the gallery.</summary>
    private void ApplyMatches(ShopProduct product, IReadOnlyList<Guid> wanted)
    {
        if (product.Matches.OrderBy(m => m.SortOrder).Select(m => m.MatchedProductId).SequenceEqual(wanted))
        {
            return;
        }

        db.RemoveRange(product.Matches);
        foreach (var match in wanted.Select((id, index) => ShopProductMatch.At(index, id)))
        {
            product.Matches.Add(match);
            db.Entry(match).State = EntityState.Added;
        }
    }

    /// <summary>A place in the gallery has nothing of its own to keep: a changed gallery is written anew.</summary>
    private void ApplyImages(ShopProduct product, IReadOnlyList<Guid> wanted)
    {
        if (product.Images.OrderBy(i => i.SortOrder).Select(i => i.MediaAssetId).SequenceEqual(wanted))
        {
            return;
        }

        db.RemoveRange(product.Images);
        foreach (var image in wanted.Select((mediaId, index) => ShopProductImage.At(index, mediaId)))
        {
            product.Images.Add(image);
            db.Entry(image).State = EntityState.Added;
        }
    }

    /// <summary>Adds to the stored value in the database, whatever sales have made of it. Needs a transaction.</summary>
    /// <returns>False when there is less than would be taken away.</returns>
    private async Task<bool> ChangeStockAsync(
        ShopProduct product, ShopProductVariant changed, decimal change, CancellationToken ct)
    {
        if (change == 0)
        {
            return true;
        }

        var variant = db.Set<ShopProductVariant>().Where(v => v.Id == changed.Id);
        var rows = await variant
            .Where(v => v.StockQuantity + change >= 0 && v.StockQuantity + change <= SaleQuantity.Max)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.StockQuantity, v => v.StockQuantity + change), ct);
        if (rows == 0)
        {
            return false;
        }

        // The row stays locked until the commit.
        var stock = await variant.Select(v => v.StockQuantity).SingleAsync(ct);
        audit.Record(new AuditEntry(
            "ShopProductVariant.StockChanged",
            nameof(ShopProductVariant),
            changed.Id,
            new Dictionary<string, string>
            {
                ["name"] = NameOf(product, changed),
                ["from"] = Invariant(stock - change),
                ["to"] = Invariant(stock),
            }));
        return true;

        static string Invariant(decimal value) => FormattableString.Invariant($"{value:0.##}");
    }

    /// <summary>What the log calls a colour: it has no name when the product comes in one only.</summary>
    private static string NameOf(ShopProduct product, ShopProductVariant variant) =>
        string.Join(' ', new[] { product.Name, variant.ColorName, variant.SizeName }.OfType<string>());

    /// <summary>Of the gallery and the colours.</summary>
    private static IEnumerable<Guid> ImagesOf(ShopProductValues values) =>
        [.. values.ImageIds, .. values.Variants.Select(v => v.ImageMediaId).OfType<Guid>()];

    private async Task<Error?> FindMissingReferenceAsync(Guid? id, ShopProductValues values, CancellationToken ct)
    {
        if (!await db.Set<ShopCategory>().AnyAsync(c => c.Id == values.CategoryId, ct))
        {
            return ShopErrors.CategoryNotFound.For(nameof(ShopProductInput.CategoryId));
        }

        var found = await media.FindAsync([.. ImagesOf(values).Distinct()], ct);
        if (values.ImageIds.Any(id => !found.ContainsKey(id)))
        {
            return ShopErrors.ImageNotFound.For(nameof(ShopProductInput.ImageIds));
        }

        for (var i = 0; i < values.Variants.Count; i++)
        {
            if (values.Variants[i].ImageMediaId is { } image && !found.ContainsKey(image))
            {
                return ShopErrors.ImageNotFound.For(VariantField(i, nameof(ShopProductVariantInput.ImageMediaId)));
            }
        }

        if (values.Garment.SizeChartId is { } chart && !await db.Set<SizeChart>().AnyAsync(c => c.Id == chart, ct))
        {
            return ShopErrors.SizeChartNotFound.For(nameof(ShopProductInput.SizeChartId));
        }

        var matches = values.Garment.MatchIds;
        if (matches.Count > 0
            && (matches.Any(m => m == id) || await db.Set<ShopProduct>().CountAsync(p => matches.Contains(p.Id), ct) < matches.Count))
        {
            return ShopErrors.ProductNotFound.For(nameof(ShopProductInput.MatchIds));
        }

        return null;
    }

    private Task<bool> IsSlugTakenAsync(string slug, Guid exceptId, CancellationToken ct) =>
        db.Set<ShopProduct>().AnyAsync(p => p.Slug == slug && p.Id != exceptId, ct);
}
