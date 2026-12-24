using Orak.Modules.Shop.Domain;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// The product form: stored values on the way out, whatever was typed on the way in. Numbers are text, because people
/// type Persian digits.
/// </summary>
public sealed class ShopProductInput
{
    public const int NameMaxLength = CatalogFields.NameMaxLength;
    public const int TextMaxLength = CatalogFields.TextMaxLength;
    public const int MaxVariants = 50;

    /// <summary>Of a garment: every colour in every size.</summary>
    public const int MaxGarmentVariants = 200;

    /// <summary>What a buyer sees beside a garment has to stay a choice of the shop.</summary>
    public const int MaxMatches = 4;
    public const int MaxPreparationDays = 90;
    public const int MaxImages = 12;

    /// <summary>What <see cref="ShopProductService.GetAsync"/> gave, to notice a change by somebody else.</summary>
    public byte[]? Version { get; set; }

    public Guid? CategoryId { get; set; }

    public string? Name { get; set; }

    /// <summary>Empty means: made from the name.</summary>
    public string? Slug { get; set; }

    public string? ShortDescription { get; set; }

    /// <summary>Unsafe until the service has sanitized it.</summary>
    public string? DescriptionHtml { get; set; }

    public SaleUnit SaleUnit { get; set; } = SaleUnit.Metre;

    /// <summary>For one unit, in whole Toman.</summary>
    public string? PriceToman { get; set; }

    // Technical defaults of A-20.
    public string? MinQuantity { get; set; } = PersianNumber.Format(1);

    public string? QuantityStep { get; set; } = PersianNumber.Format(0.5m);

    /// <summary>A colour with this much or less is low on stock; empty for the limit of the shop, zero for never.</summary>
    public string? LowStockQuantity { get; set; }

    public string? WidthCm { get; set; }

    public string? Composition { get; set; }

    public string? UsageText { get; set; }

    public string? CareText { get; set; }

    // The next ten count only in a shop for clothing.
    public Guid? SizeChartId { get; set; }

    public GarmentFit? Fit { get; set; }

    public GarmentStretch? Stretch { get; set; }

    public GarmentSheerness? Sheerness { get; set; }

    /// <summary>Of the person in the pictures.</summary>
    public string? ModelHeightCm { get; set; }

    public string? ModelSize { get; set; }

    /// <summary>What a buyer is asked for who wants it sewn to measure.</summary>
    public List<BodyMeasure> AskedMeasures { get; set; } = [];

    /// <summary>Working days to sew it to measure.</summary>
    public string? PreparationDays { get; set; }

    /// <summary>What one costs more when it is sewn to measure; empty for the same price.</summary>
    public string? SewingExtraToman { get; set; }

    /// <summary>Products to wear with it, in the order of the site.</summary>
    public List<Guid> MatchIds { get; set; } = [];

    public bool IsFeatured { get; set; }

    public PublishStatus Status { get; set; } = PublishStatus.Draft;

    public string? SortOrder { get; set; } = PersianNumber.Format(0);

    public string? SeoTitle { get; set; }

    public string? SeoDescription { get; set; }

    /// <summary>
    /// In the order of the site. In a shop for clothing every one is a colour in a size: all that are missing can no longer
    /// be chosen, and the others can.
    /// </summary>
    public List<ShopProductVariantInput> Variants { get; set; } = [new()];

    /// <summary>Images of the media module in the order of the site; the first is the cover.</summary>
    public List<Guid> ImageIds { get; set; } = [];
}
