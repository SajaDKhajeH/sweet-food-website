namespace Orak.Modules.Shop.Domain;

/// <summary>Validated and normalized; only <see cref="Services.ShippingMethodValidator"/> makes them from input.</summary>
internal sealed record ShippingMethodValues(
    string Name, string? Description, decimal PriceRial, bool IsPaidToCarrier, bool IsActive, decimal? FreeFromRial = null);
