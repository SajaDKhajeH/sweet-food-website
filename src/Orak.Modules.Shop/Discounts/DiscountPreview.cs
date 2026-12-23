using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Discounts;

/// <summary>What a form would do if it were stored now, whatever its dates are.</summary>
/// <param name="ProductCount">The published products it is for.</param>
/// <param name="ReducedCount">Those of them that would really be cheaper; the same for a discount of the order.</param>
/// <param name="ProductName">One of them, as an example; null when there is none.</param>
/// <param name="SaleUnit">Of the example.</param>
/// <param name="Price">Of the example with this discount alone; null for a discount of the order.</param>
/// <param name="GoodsToman">For a discount of the order: an example of what the goods cost.</param>
/// <param name="AmountToman">What it takes off those.</param>
public sealed record DiscountPreview(
    int ProductCount,
    int ReducedCount,
    string? ProductName,
    SaleUnit SaleUnit,
    ProductPrice? Price,
    decimal GoodsToman,
    decimal AmountToman);
