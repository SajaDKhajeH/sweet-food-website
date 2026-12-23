namespace Orak.Modules.Shop.Domain;

/// <summary>What a discount takes off. Numeric values are stored in the database.</summary>
public enum DiscountValueKind
{
    Percent = 1,

    /// <summary>Of each unit for <see cref="DiscountKind.ProductSale"/>, else of the whole order.</summary>
    Amount = 2,

    /// <summary>For <see cref="DiscountKind.Code"/> only.</summary>
    FreeShipping = 3,
}
