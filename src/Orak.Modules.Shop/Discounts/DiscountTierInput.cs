namespace Orak.Modules.Shop.Discounts;

/// <summary>A step of a discount by quantity, as typed.</summary>
public sealed class DiscountTierInput
{
    public string? From { get; set; }

    public string? Percent { get; set; }
}
