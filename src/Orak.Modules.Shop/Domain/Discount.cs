using Orak.Modules.Shop.Discounts;
using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>
/// A discount of any kind (ADR-0021). An order keeps what it got, so that a later change here does not alter it.
/// </summary>
internal sealed class Discount : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }

    /// <summary>Never changes.</summary>
    public DiscountKind Kind { get; private set; }

    /// <summary>For the owner. Buyers see that of a <see cref="DiscountKind.Cart"/> discount.</summary>
    public string Name { get; private set; } = string.Empty;

    public DiscountValueKind ValueKind { get; private set; }

    /// <summary>Percent or Rial; null for free shipping and for a discount with tiers.</summary>
    public decimal? Value { get; private set; }

    /// <summary>The most that a percentage takes off an order.</summary>
    public decimal? MaxAmountRial { get; private set; }

    /// <summary>What the goods it is for have to cost together.</summary>
    public decimal? MinGoodsRial { get; private set; }

    public DiscountScope Scope { get; private set; }

    /// <summary>The goods whose lengths or numbers the tiers count; null for the other kinds.</summary>
    public SaleUnit? SaleUnit { get; private set; }

    /// <summary>Null: from the start.</summary>
    public DateTimeOffset? StartsAt { get; private set; }

    /// <summary>The first moment without it; null: without an end.</summary>
    public DateTimeOffset? EndsAt { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>In upper case; unique within the tenant.</summary>
    public string? Code { get; private set; }

    /// <summary>How many orders can use the code.</summary>
    public int? MaxUses { get; private set; }

    /// <summary>How many orders of one buyer can use the code.</summary>
    public int? MaxUsesPerBuyer { get; private set; }

    public bool IsFirstPurchaseOnly { get; private set; }

    /// <summary>The only number that can use the code. Personal data: never logged.</summary>
    public string? BuyerMobile { get; private set; }

    /// <summary>Counts goods that have a discount of their own as well.</summary>
    public bool IncludesDiscounted { get; private set; }

    public ICollection<DiscountTier> Tiers { get; } = [];

    public ICollection<DiscountTarget> Targets { get; } = [];

    public static Discount Of(DiscountKind kind) => new() { Kind = kind };

    internal void Apply(DiscountValues values)
    {
        Name = values.Name;
        ValueKind = values.ValueKind;
        Value = values.Value;
        MaxAmountRial = values.MaxAmountRial;
        MinGoodsRial = values.MinGoodsRial;
        Scope = values.Scope;
        SaleUnit = values.SaleUnit;
        StartsAt = values.StartsAt;
        EndsAt = values.EndsAt;
        IsActive = values.IsActive;
        Code = values.Code;
        MaxUses = values.MaxUses;
        MaxUsesPerBuyer = values.MaxUsesPerBuyer;
        IsFirstPurchaseOnly = values.IsFirstPurchaseOnly;
        BuyerMobile = values.BuyerMobile;
        IncludesDiscounted = values.IncludesDiscounted;
    }

    /// <summary>Ends it at once. One that has not begun is only switched off.</summary>
    internal void End(DateTimeOffset now)
    {
        if (StartsAt >= now)
        {
            IsActive = false;
        }
        else if (EndsAt is null || EndsAt > now)
        {
            EndsAt = now;
        }
    }
}
