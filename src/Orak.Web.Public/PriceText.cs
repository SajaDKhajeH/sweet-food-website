using Orak.Modules.Shop.Domain;

namespace Orak.Web.Public;

/// <summary>A price of one unit, with the one before it crossed out when it is lower.</summary>
/// <param name="Toman">What it costs now.</param>
/// <param name="ListToman">What it costs without a discount.</param>
/// <param name="Unit">What it is the price of.</param>
internal sealed record PriceText(decimal Toman, decimal ListToman, SaleUnit Unit);
