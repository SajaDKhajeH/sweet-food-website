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

    internal static Error For(this Error error, string field) =>
        error with { Details = new Dictionary<string, string> { [Field] = field } };
}
