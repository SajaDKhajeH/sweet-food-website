namespace Orak.Modules.Shop.Discounts;

/// <summary>What the owner can choose from, by name.</summary>
public sealed record DiscountChoices(IReadOnlyList<DiscountChoice> Categories, IReadOnlyList<DiscountChoice> Products);
