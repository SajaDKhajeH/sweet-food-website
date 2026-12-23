namespace Orak.Modules.Shop.Domain;

/// <summary>What was taken off an order as a whole. The share of each line is in the line.</summary>
/// <param name="CodeId">The discount of the code; null when none was used.</param>
/// <param name="Code">The code itself.</param>
/// <param name="CartId">The discount of the cart; null when there was none.</param>
/// <param name="CartName">Its name.</param>
/// <param name="ShippingRial">What the code took off the shipping.</param>
internal sealed record OrderDiscounts(Guid? CodeId, string? Code, Guid? CartId, string? CartName, decimal ShippingRial);
