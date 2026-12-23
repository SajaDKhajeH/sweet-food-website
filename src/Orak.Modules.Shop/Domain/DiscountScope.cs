namespace Orak.Modules.Shop.Domain;

/// <summary>Which goods a discount is for. Numeric values are stored in the database.</summary>
public enum DiscountScope
{
    All = 1,
    Categories = 2,
    Products = 3,
}
