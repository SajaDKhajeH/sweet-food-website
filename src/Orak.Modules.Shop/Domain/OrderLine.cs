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

    public SaleUnit SaleUnit { get; private set; }

    public decimal UnitPriceRial { get; private set; }

    public decimal Quantity { get; private set; }

    /// <summary>Rounded to whole Toman (ADR-0015).</summary>
    public decimal LineTotalRial { get; private set; }

    public static OrderLine Of(
        int number,
        Guid productId,
        Guid variantId,
        string productName,
        string? colorName,
        SaleUnit saleUnit,
        decimal unitPriceRial,
        decimal quantity,
        decimal lineTotalRial) => new()
        {
            LineNumber = number,
            ProductId = productId,
            VariantId = variantId,
            ProductName = productName,
            ColorName = colorName,
            SaleUnit = saleUnit,
            UnitPriceRial = unitPriceRial,
            Quantity = quantity,
            LineTotalRial = lineTotalRial,
        };
}
