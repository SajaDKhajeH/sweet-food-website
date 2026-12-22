using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>The settings only a shop has. One row per tenant, created with it.</summary>
internal sealed class ShopSettings : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }

    public string? HeroTitle { get; private set; }

    public string? HeroText { get; private set; }

    /// <summary>An image of the media module.</summary>
    public Guid? HeroMediaId { get; private set; }

    /// <summary>While false, the shop is a catalogue: prices without a cart (SHOP.md §3).</summary>
    public bool IsOnlineOrderingEnabled { get; private set; }
}
