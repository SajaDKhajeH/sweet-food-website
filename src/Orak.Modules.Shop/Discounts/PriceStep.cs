namespace Orak.Modules.Shop.Discounts;

/// <summary>The price of a product from a quantity on.</summary>
/// <param name="From">The smallest quantity it is for.</param>
/// <param name="Toman">For one unit.</param>
/// <param name="Percent">To show beside it, never more than it really is; zero without a discount.</param>
/// <param name="DiscountId">What makes the price; null without a discount.</param>
/// <param name="EndsAt">The first moment without the discount; null when no end is known.</param>
public sealed record PriceStep(decimal From, decimal Toman, int Percent, Guid? DiscountId = null, DateTimeOffset? EndsAt = null);
