using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>Never changes: later edits of the catalogue do not alter an order.</summary>
internal sealed class OrderLine : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }

    public Guid OrderId { get; private set; }

    public Guid ProductId { get; private set; }

    public Guid VariantId { get; private set; }

    /// <summary>From 1, in the order of the cart.</summary>
    public int LineNumber { get; private set; }

    public string ProductName { get; private set; } = string.Empty;

    public string? ColorName { get; private set; }

    /// <summary>As <see cref="ShopProductVariant.SizeName"/>.</summary>
    public string? SizeName { get; private set; }

    /// <summary>Of the buyer, for sewing to measure: a <see cref="Services.MeasureValues"/>. Personal data.</summary>
    public string? Measures { get; private set; }

    public SaleUnit SaleUnit { get; private set; }

    /// <summary>What the product cost before a discount; the same as <see cref="UnitPriceRial"/> without one.</summary>
    public decimal ListPriceRial { get; private set; }

    /// <summary>The discount that made the price; null without one.</summary>
    public Guid? DiscountId { get; private set; }

    /// <summary>What it was sold for.</summary>
    public decimal UnitPriceRial { get; private set; }

    public decimal Quantity { get; private set; }

    /// <summary>Rounded to whole Toman (ADR-0015).</summary>
    public decimal LineTotalRial { get; private set; }

    /// <summary>Its share of <see cref="Order.DiscountRial"/>.</summary>
    public decimal OrderDiscountRial { get; private set; }

    /// <summary>What the buyer pays for it.</summary>
    public decimal NetRial => LineTotalRial - OrderDiscountRial;

    public static OrderLine Of(
        int number,
        Guid productId,
        Guid variantId,
        string productName,
        string? colorName,
        string? sizeName,
        SaleUnit saleUnit,
        decimal unitPriceRial,
        decimal quantity,
        decimal lineTotalRial,
        decimal? listPriceRial = null,
        Guid? discountId = null,
        decimal orderDiscountRial = 0,
        string? measures = null) => new()
        {
            LineNumber = number,
            ProductId = productId,
            VariantId = variantId,
            ProductName = productName,
            ColorName = colorName,
            SizeName = sizeName,
            Measures = measures,
            SaleUnit = saleUnit,
            UnitPriceRial = unitPriceRial,
            Quantity = quantity,
            LineTotalRial = lineTotalRial,
            ListPriceRial = listPriceRial ?? unitPriceRial,
            DiscountId = discountId,
            OrderDiscountRial = orderDiscountRial,
        };
}
