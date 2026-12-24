namespace Orak.Modules.Shop.Reports;

/// <summary>What a row of the best sellers is.</summary>
public enum BestSellerGroup
{
    Product = 1,

    /// <summary>In a shop for clothing: a colour in a size.</summary>
    Color = 2,
    Category = 3,

    /// <summary>Of all products together, so that the next purchase has the right sizes.</summary>
    Size = 4,
}
