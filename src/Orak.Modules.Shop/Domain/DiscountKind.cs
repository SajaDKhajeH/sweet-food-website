namespace Orak.Modules.Shop.Domain;

/// <summary>How a discount reaches the buyer (DISCOUNT-PRODUCT-PLAN.md §3). Numeric values are stored in the database.</summary>
public enum DiscountKind
{
    /// <summary>The price of the product itself is lower, and the one before it is shown crossed out.</summary>
    ProductSale = 1,

    /// <summary>The more of a line, the lower its price.</summary>
    Quantity = 2,

    /// <summary>Off the whole order, by itself, from an amount on.</summary>
    Cart = 3,

    /// <summary>Off the whole order for who types the code.</summary>
    Code = 4,
}
