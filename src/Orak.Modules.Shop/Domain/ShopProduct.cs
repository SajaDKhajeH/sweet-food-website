using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

internal sealed class ShopProduct : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }

    public Guid CategoryId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Unique within the tenant; part of the public address.</summary>
    public string Slug { get; private set; } = string.Empty;

    public string? ShortDescription { get; private set; }

    /// <summary>Sanitized.</summary>
    public string? DescriptionHtml { get; private set; }

    public SaleUnit SaleUnit { get; private set; }

    /// <summary>For one <see cref="SaleUnit"/>, the same for every variant.</summary>
    public decimal UnitPriceRial { get; private set; }

    public decimal MinQuantity { get; private set; }

    /// <summary>A buyer takes <see cref="MinQuantity"/> plus any number of these.</summary>
    public decimal QuantityStep { get; private set; }

    /// <summary>Instead of the one of the shop: a colour with this much or less is low on stock. Zero for never.</summary>
    public decimal? LowStockQuantity { get; private set; }

    public int? WidthCm { get; private set; }

    public string? Composition { get; private set; }

    public string? UsageText { get; private set; }

    public string? CareText { get; private set; }

    // The next nine are of a garment only (ADR-0025).
    public Guid? SizeChartId { get; private set; }

    public GarmentFit? Fit { get; private set; }

    public GarmentStretch? Stretch { get; private set; }

    public GarmentSheerness? Sheerness { get; private set; }

    /// <summary>Of the person in the pictures.</summary>
    public int? ModelHeightCm { get; private set; }

    /// <summary>What that person wears.</summary>
    public string? ModelSize { get; private set; }

    /// <summary>What a buyer is asked for who wants it sewn to measure.</summary>
    public BodyMeasure AskedMeasures { get; private set; }

    /// <summary>Working days to sew it to measure.</summary>
    public int? PreparationDays { get; private set; }

    /// <summary>What one costs more when it is sewn to measure; null for the same price.</summary>
    public decimal? SewingExtraRial { get; private set; }

    public bool IsFeatured { get; private set; }

    public PublishStatus Status { get; private set; }

    /// <summary>Lower comes first; products with the same number show the newest first.</summary>
    public int SortOrder { get; private set; }

    public string? SeoTitle { get; private set; }

    public string? SeoDescription { get; private set; }

    /// <summary>Changes with every save of the form, also when only a variant or an image changed; not with a sale.</summary>
    public byte[] RowVersion { get; private set; } = [];

    /// <summary>At least one.</summary>
    public ICollection<ShopProductVariant> Variants { get; } = [];

    public ICollection<ShopProductImage> Images { get; } = [];

    /// <summary>Of a garment: what to wear with it.</summary>
    public ICollection<ShopProductMatch> Matches { get; } = [];

    internal void ChangePrice(decimal unitPriceRial) => UnitPriceRial = unitPriceRial;

    /// <summary>Everything except the variants, images and matches, which the service compares with the stored ones.</summary>
    internal void Apply(ShopProductValues values)
    {
        CategoryId = values.CategoryId;
        Name = values.Name;
        Slug = values.Slug;
        ShortDescription = values.ShortDescription;
        DescriptionHtml = values.DescriptionHtml;
        SaleUnit = values.SaleUnit;
        UnitPriceRial = values.UnitPriceRial;
        MinQuantity = values.MinQuantity;
        QuantityStep = values.QuantityStep;
        LowStockQuantity = values.LowStockQuantity;
        WidthCm = values.WidthCm;
        Composition = values.Composition;
        UsageText = values.UsageText;
        CareText = values.CareText;
        SizeChartId = values.Garment.SizeChartId;
        Fit = values.Garment.Fit;
        Stretch = values.Garment.Stretch;
        Sheerness = values.Garment.Sheerness;
        ModelHeightCm = values.Garment.ModelHeightCm;
        ModelSize = values.Garment.ModelSize;
        AskedMeasures = values.Garment.AskedMeasures;
        PreparationDays = values.Garment.PreparationDays;
        SewingExtraRial = values.Garment.SewingExtraRial;
        IsFeatured = values.IsFeatured;
        Status = values.Status;
        SortOrder = values.SortOrder;
        SeoTitle = values.SeoTitle;
        SeoDescription = values.SeoDescription;
    }
}
