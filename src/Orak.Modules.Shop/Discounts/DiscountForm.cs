namespace Orak.Modules.Shop.Discounts;

/// <param name="Input">As it is stored.</param>
/// <param name="State">Whether it counts now.</param>
/// <param name="HasOrders">Then it can be ended, not deleted. Also when all of them were cancelled.</param>
public sealed record DiscountForm(DiscountInput Input, DiscountState State, bool HasOrders);
