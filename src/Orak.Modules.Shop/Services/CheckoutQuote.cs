using Orak.Modules.Shop.Discounts;

namespace Orak.Modules.Shop.Services;

/// <summary>What a cart costs now.</summary>
/// <param name="Price">Of the goods; all of them can be bought.</param>
/// <param name="ShippingMethods">Those the buyer can choose from, with their price for this cart.</param>
/// <param name="Fingerprint">Changes with every price and quantity in it; the form sends back the one the buyer saw.</param>
public sealed record CheckoutQuote(CartPrice Price, IReadOnlyList<CheckoutShipping> ShippingMethods, string Fingerprint);
