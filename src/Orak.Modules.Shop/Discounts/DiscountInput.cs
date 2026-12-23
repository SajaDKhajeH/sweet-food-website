using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Discounts;

/// <summary>The form of a discount, as typed. What does not belong to its kind is not read.</summary>
public sealed class DiscountInput
{
    public const int NameMaxLength = 100;
    public const int MaxTiers = 5;
    public const int MaxTargets = 200;

    /// <summary>Cannot be changed once it is stored.</summary>
    public DiscountKind Kind { get; set; } = DiscountKind.ProductSale;

    public string? Name { get; set; }

    public DiscountValueKind ValueKind { get; set; } = DiscountValueKind.Percent;

    public string? Percent { get; set; }

    /// <summary>Of a unit for a product, else of the order.</summary>
    public string? AmountToman { get; set; }

    /// <summary>The most a percentage takes off an order; empty for no limit.</summary>
    public string? MaxAmountToman { get; set; }

    /// <summary>Must be there for a discount of the cart.</summary>
    public string? MinGoodsToman { get; set; }

    public SaleUnit SaleUnit { get; set; } = SaleUnit.Metre;

    /// <summary>Those without any text are left out.</summary>
    public List<DiscountTierInput> Tiers { get; set; } = [];

    public DiscountScope Scope { get; set; } = DiscountScope.All;

    public List<Guid> CategoryIds { get; set; } = [];

    public List<Guid> ProductIds { get; set; } = [];

    /// <summary>Jalali; empty for at once.</summary>
    public string? StartDate { get; set; }

    /// <summary>Such as 18:30; empty for the start of the day.</summary>
    public string? StartTime { get; set; }

    /// <summary>Jalali, and part of the discount; empty for no end.</summary>
    public string? EndDate { get; set; }

    /// <summary>The moment it is over; empty for the end of the day.</summary>
    public string? EndTime { get; set; }

    public bool IsActive { get; set; } = true;

    public string? Code { get; set; }

    public string? MaxUses { get; set; }

    public string? MaxUsesPerBuyer { get; set; }

    public bool IsFirstPurchaseOnly { get; set; }

    public string? BuyerMobile { get; set; }

    public bool IncludesDiscounted { get; set; }
}
