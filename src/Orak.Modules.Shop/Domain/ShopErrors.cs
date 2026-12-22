using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Domain;

internal static class ShopErrors
{
    /// <summary>Key in the details of a validation error: the property that caused it.</summary>
    internal const string Field = "field";

    public static readonly Error NameRequired = new Error("shop.catalog.name_required", "Shop.Catalog.NameRequired");

    public static readonly Error TextTooLong = new Error("shop.catalog.text_too_long", "Shop.Catalog.TextTooLong");

    public static readonly Error SlugInvalid = new Error("shop.catalog.slug_invalid", "Shop.Catalog.SlugInvalid");

    public static readonly Error SlugTaken = new Error("shop.catalog.slug_taken", "Shop.Catalog.SlugTaken");

    public static readonly Error StatusInvalid = new Error("shop.catalog.status_invalid", "Shop.Catalog.StatusInvalid");

    public static readonly Error ImageNotFound = new Error("shop.catalog.image_not_found", "Shop.Catalog.ImageNotFound");

    public static readonly Error CategoryNotFound = new Error("shop.category.not_found", "Shop.Category.NotFound");

    public static readonly Error CategoryHasProducts =
        new Error("shop.category.has_products", "Shop.Category.HasProducts");

    public static readonly Error PageNotFound = new Error("shop.page.not_found", "Shop.Page.NotFound");

    public static readonly Error PageEmpty = new Error("shop.page.empty", "Shop.Page.Empty");

    /// <summary>A starter page whose text nobody has written yet.</summary>
    public static readonly Error PageHasPlaceholder =
        new Error("shop.page.has_placeholder", "Shop.Page.HasPlaceholder");

    public static readonly Error ProductNotFound = new Error("shop.product.not_found", "Shop.Product.NotFound");

    /// <summary>Somebody else saved the product since it was opened.</summary>
    public static readonly Error ProductConflict = new Error("shop.product.conflict", "Shop.Product.Conflict");

    public static readonly Error CategoryRequired =
        new Error("shop.product.category_required", "Shop.Product.CategoryRequired");

    public static readonly Error UnitInvalid = new Error("shop.product.unit_invalid", "Shop.Product.UnitInvalid");

    public static readonly Error PriceInvalid = new Error("shop.product.price_invalid", "Shop.Product.PriceInvalid");

    public static readonly Error QuantityInvalid =
        new Error("shop.product.quantity_invalid", "Shop.Product.QuantityInvalid");

    public static readonly Error QuantityNotWhole =
        new Error("shop.product.quantity_not_whole", "Shop.Product.QuantityNotWhole");

    public static readonly Error WidthInvalid = new Error("shop.product.width_invalid", "Shop.Product.WidthInvalid");

    public static readonly Error SortOrderInvalid =
        new Error("shop.product.sort_order_invalid", "Shop.Product.SortOrderInvalid");

    public static readonly Error VariantRequired =
        new Error("shop.product.variant_required", "Shop.Product.VariantRequired");

    public static readonly Error TooManyVariants =
        new Error("shop.product.too_many_variants", "Shop.Product.TooManyVariants");

    public static readonly Error ColorNameRequired =
        new Error("shop.product.color_name_required", "Shop.Product.ColorNameRequired");

    public static readonly Error ColorNameRepeated =
        new Error("shop.product.color_name_repeated", "Shop.Product.ColorNameRepeated");

    public static readonly Error ColorInvalid = new Error("shop.product.color_invalid", "Shop.Product.ColorInvalid");

    public static readonly Error StockInvalid = new Error("shop.product.stock_invalid", "Shop.Product.StockInvalid");

    /// <summary>More was taken away than sales have left meanwhile.</summary>
    public static readonly Error StockTooLow = new Error("shop.product.stock_too_low", "Shop.Product.StockTooLow");

    public static readonly Error TooManyImages =
        new Error("shop.product.too_many_images", "Shop.Product.TooManyImages");

    internal static Error For(this Error error, string field) =>
        error with { Details = new Dictionary<string, string> { [Field] = field } };
}
