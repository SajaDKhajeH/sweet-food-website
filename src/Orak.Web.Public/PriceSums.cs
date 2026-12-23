using Orak.Modules.Shop.Discounts;

namespace Orak.Web.Public;

/// <summary>What the goods of a cart cost, row by row.</summary>
/// <param name="Price">The cart.</param>
/// <param name="HasTotal">Whether the last row says what is left.</param>
internal sealed record PriceSums(CartPrice Price, bool HasTotal);
