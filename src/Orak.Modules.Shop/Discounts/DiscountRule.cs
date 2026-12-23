using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;

namespace Orak.Modules.Shop.Discounts;

/// <summary>A discount in the units of the calculation. What each value means: <see cref="Discount"/>.</summary>
internal sealed record DiscountRule(
    Guid Id,
    DiscountKind Kind,
    string Name,
    DiscountValueKind ValueKind,
    decimal Value,
    decimal? MaxAmountToman,
    decimal? MinGoodsToman,
    DiscountScope Scope,
    IReadOnlySet<Guid> TargetIds,
    SaleUnit? SaleUnit,
    IReadOnlyList<(decimal From, decimal Percent)> Tiers,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    string? Code,
    bool IncludesDiscounted)
{
    public static DiscountRule Of(Discount discount)
    {
        const int rial = ShopProductValidator.RialPerToman;
        return new DiscountRule(
            discount.Id,
            discount.Kind,
            discount.Name,
            discount.ValueKind,
            (discount.Value ?? 0) / (discount.ValueKind == DiscountValueKind.Amount ? rial : 1),
            discount.MaxAmountRial / rial,
            discount.MinGoodsRial / rial,
            discount.Scope,
            discount.Targets.Select(t => t.CategoryId ?? t.ProductId!.Value).ToHashSet(),
            discount.SaleUnit,
            [.. discount.Tiers.OrderBy(t => t.FromQuantity).Select(t => (t.FromQuantity, t.Percent))],
            discount.StartsAt,
            discount.EndsAt,
            discount.Code,
            discount.IncludesDiscounted);
    }

    public bool IsLive(DateTimeOffset now) => !(StartsAt > now) && !(EndsAt <= now);

    public bool IsFor(Guid productId, Guid categoryId) => Scope switch
    {
        DiscountScope.Categories => TargetIds.Contains(categoryId),
        DiscountScope.Products => TargetIds.Contains(productId),
        _ => true,
    };
}
