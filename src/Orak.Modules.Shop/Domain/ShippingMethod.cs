using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>A way to send an order. An order keeps the name and price it was made with.</summary>
internal sealed class ShippingMethod : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    /// <summary>For the whole order; zero when it is free or paid to the carrier.</summary>
    public decimal PriceRial { get; private set; }

    /// <summary>Goods for this much are sent without a price; null when there is no such offer.</summary>
    public decimal? FreeFromRial { get; private set; }

    /// <summary>The buyer pays the carrier on delivery.</summary>
    public bool IsPaidToCarrier { get; private set; }

    /// <summary>Offered at the checkout.</summary>
    public bool IsActive { get; private set; }

    public int SortOrder { get; private set; }

    internal void Apply(ShippingMethodValues values)
    {
        Name = values.Name;
        Description = values.Description;
        PriceRial = values.PriceRial;
        FreeFromRial = values.FreeFromRial;
        IsPaidToCarrier = values.IsPaidToCarrier;
        IsActive = values.IsActive;
    }

    internal void PlaceAt(int sortOrder) => SortOrder = sortOrder;
}
