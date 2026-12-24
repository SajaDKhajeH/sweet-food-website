using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>A colour of a product, or one size of it in a shop for clothing, with its own stock.</summary>
internal sealed class ShopProductVariant : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }

    public Guid ProductId { get; private set; }

    /// <summary>Null for the single variant of a product without colours.</summary>
    public string? ColorName { get; private set; }

    /// <summary>
    /// Null for everything that has no sizes; <see cref="Services.SizeNames.MadeToMeasure"/> for sewing to measure, whose
    /// stock is how many the shop still takes on.
    /// </summary>
    public string? SizeName { get; private set; }

    public string? ColorHex { get; private set; }

    /// <summary>An image of the media module.</summary>
    public Guid? ImageMediaId { get; private set; }

    /// <summary>
    /// Never written through a tracked entity: a sale may have changed it since it was read. Change it with an UPDATE
    /// that adds to the stored value.
    /// </summary>
    public decimal StockQuantity { get; private set; }

    public bool IsActive { get; private set; }

    public int SortOrder { get; private set; }

    /// <summary>It has orders, so it stays, but nobody can choose it any more.</summary>
    internal void Retire() => IsActive = false;

    /// <summary>Everything except the stock.</summary>
    internal void Apply(ShopProductVariantValues values, int sortOrder)
    {
        ColorName = values.ColorName;
        SizeName = values.SizeName;
        ColorHex = values.ColorHex;
        ImageMediaId = values.ImageMediaId;
        IsActive = values.IsActive;
        SortOrder = sortOrder;
    }
}
