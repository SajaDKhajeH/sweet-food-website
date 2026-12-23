using Orak.Modules.Shop.Discounts;

namespace Orak.Web.Public;

/// <summary>The field of the discount code, in the cart and at the checkout.</summary>
/// <param name="Code">What the cart says about the code; null when there is none.</param>
/// <param name="IsTooOften">Somebody typed too many, and this one was not looked at.</param>
/// <param name="Typed">What stands in the field.</param>
/// <param name="Address">Where its buttons send the form; null for where it goes anyway.</param>
internal sealed record TypedCode(CartCode? Code, bool IsTooOften = false, string? Typed = null, string? Address = null);
