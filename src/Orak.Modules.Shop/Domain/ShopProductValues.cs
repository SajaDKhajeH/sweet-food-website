using Orak.SharedKernel.Publishing;

namespace Orak.Modules.Shop.Domain;

/// <summary>Validated and normalized; only <see cref="Services.ShopProductValidator"/> makes them from input.</summary>
internal sealed record ShopProductValues(
    Guid CategoryId,
    string Name,
    string Slug,
    string? ShortDescription,
    string? DescriptionHtml,
    SaleUnit SaleUnit,
    decimal UnitPriceRial,
    decimal MinQuantity,
    decimal QuantityStep,
    decimal? LowStockQuantity,
    int? WidthCm,
    string? Composition,
    string? UsageText,
    string? CareText,
    bool IsFeatured,
    PublishStatus Status,
    int SortOrder,
    string? SeoTitle,
    string? SeoDescription,
    IReadOnlyList<ShopProductVariantValues> Variants,
    IReadOnlyList<Guid> ImageIds,
    GarmentValues Garment);

/// <param name="Id">Null for a new variant.</param>
/// <param name="ColorName">Null only for the single variant of a product without colours.</param>
/// <param name="SizeName">Null for everything that has no sizes.</param>
/// <param name="ColorHex">"#" and six lower-case hexadecimal digits.</param>
/// <param name="ImageMediaId">An image of the media module.</param>
/// <param name="StockChange">What to add to the stock, or to take from it.</param>
/// <param name="IsActive">Whether visitors may choose it.</param>
internal sealed record ShopProductVariantValues(
    Guid? Id,
    string? ColorName,
    string? SizeName,
    string? ColorHex,
    Guid? ImageMediaId,
    decimal StockChange,
    bool IsActive);
