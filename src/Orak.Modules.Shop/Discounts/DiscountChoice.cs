namespace Orak.Modules.Shop.Discounts;

/// <summary>A category or a product that a discount can be for.</summary>
public sealed record DiscountChoice(Guid Id, string Name);
