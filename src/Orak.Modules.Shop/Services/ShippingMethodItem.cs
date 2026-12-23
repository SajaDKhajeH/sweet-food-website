namespace Orak.Modules.Shop.Services;

/// <summary>A row of the list in the CMS.</summary>
public sealed record ShippingMethodItem(Guid Id, string Name, decimal PriceToman, decimal? FreeFromToman, bool IsPaidToCarrier, bool IsActive);
