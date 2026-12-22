namespace Orak.Modules.Shop.Services;

/// <summary>A shipping method the buyer can choose.</summary>
public sealed record CheckoutShipping(Guid Id, string Name, string? Description, decimal PriceToman, bool IsPaidToCarrier);
