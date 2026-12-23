using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Discounts;

/// <summary>A checked form, ready to be stored. What each means: <see cref="Discount"/>.</summary>
internal sealed record DiscountValues(
    string Name,
    DiscountValueKind ValueKind,
    decimal? Value,
    decimal? MaxAmountRial,
    decimal? MinGoodsRial,
    DiscountScope Scope,
    IReadOnlyCollection<Guid> TargetIds,
    SaleUnit? SaleUnit,
    IReadOnlyList<(decimal From, decimal Percent)> Tiers,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    bool IsActive,
    string? Code,
    int? MaxUses,
    int? MaxUsesPerBuyer,
    bool IsFirstPurchaseOnly,
    string? BuyerMobile,
    bool IncludesDiscounted);
