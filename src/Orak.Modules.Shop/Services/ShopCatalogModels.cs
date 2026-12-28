using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A category as a link of the site.</summary>
public sealed record ShopCategoryCard(string Name, string Slug, MediaImage? Image);

/// <summary>A category in a menu.</summary>
public sealed record ShopCategoryLink(string Name, string Slug);

/// <summary>A product as a link of the site.</summary>
/// <param name="Id">For the favourites.</param>
/// <param name="Name">Its name.</param>
/// <param name="Slug">Its address.</param>
/// <param name="Price">For one unit, by quantity.</param>
/// <param name="SaleUnit">The unit of the price.</param>
/// <param name="IsAvailable">Whether some colour has enough stock for the smallest quantity.</param>
/// <param name="Image">The cover.</param>
/// <param name="ColorCount">How many colours it has; zero when it has no names for them.</param>
/// <param name="ColorHexes">Of the first of those that say how they look, as "#rrggbb".</param>
/// <param name="Sizes">Those that can be bought now, from the smallest; none for what has no sizes.</param>
public sealed record ShopProductCard(
    Guid Id,
    string Name,
    string Slug,
    ProductPrice Price,
    SaleUnit SaleUnit,
    bool IsAvailable,
    MediaImage? Image,
    int ColorCount,
    IReadOnlyList<string> ColorHexes,
    IReadOnlyList<string> Sizes,
    ProductRating? Rating);

/// <summary>One page of products, with the number of products on all pages.</summary>
public sealed record ShopProductCards(IReadOnlyList<ShopProductCard> Items, int TotalCount);

/// <summary>What visitors can filter a list by, whatever is chosen already.</summary>
/// <param name="Colors">Of the colours that can be chosen on a product page.</param>
/// <param name="Materials">Read out of the compositions of fabric and clothing.</param>
/// <param name="Usages">Read out of the texts about the use.</param>
/// <param name="Sizes">From the smallest; only those that some product can still be bought in.</param>
/// <remarks>All but the sizes begin with what the most products have.</remarks>
public sealed record ShopCatalogOptions(
    IReadOnlyList<ShopColorOption> Colors, IReadOnlyList<string> Materials, IReadOnlyList<string> Usages, IReadOnlyList<string> Sizes)
{
    public static readonly ShopCatalogOptions None = new([], [], [], []);
}

/// <summary>All colours of a family, or one that nobody gave a colour code.</summary>
/// <param name="Family">Null for a colour without a code.</param>
/// <param name="Name">As the staff wrote it; null for a family.</param>
public sealed record ShopColorOption(ColorFamily? Family, string? Name);

/// <param name="DescriptionHtml">Sanitized.</param>
public sealed record ShopCategoryDetails(
    Guid Id, string Name, string Slug, string? DescriptionHtml, string? SeoTitle, string? SeoDescription);

/// <param name="Id">For the favourites.</param>
/// <param name="Name">Its name.</param>
/// <param name="Slug">Its address.</param>
/// <param name="CategoryName">The name of its category.</param>
/// <param name="CategorySlug">The address of its category.</param>
/// <param name="ShortDescription">Plain text.</param>
/// <param name="DescriptionHtml">Sanitized.</param>
/// <param name="SaleUnit">The unit of the price and the quantities.</param>
/// <param name="Price">For one unit, by quantity.</param>
/// <param name="MinQuantity">The smallest quantity a buyer can take.</param>
/// <param name="QuantityStep">What a larger quantity grows by.</param>
/// <param name="WidthCm">Of the fabric.</param>
/// <param name="Composition">What it is made of.</param>
/// <param name="UsageText">What it is for.</param>
/// <param name="CareText">How to wash it.</param>
/// <param name="SeoTitle">For search engines.</param>
/// <param name="SeoDescription">For search engines.</param>
/// <param name="Images">The cover first.</param>
/// <param name="Variants">Those a visitor may choose; may be empty.</param>
/// <param name="Related">Other products of the category.</param>
/// <param name="Rating">Null without a published review.</param>
/// <param name="Garment">Null in a shop that sells no clothing.</param>
public sealed record ShopProductDetails(
    Guid Id,
    string Name,
    string Slug,
    string CategoryName,
    string CategorySlug,
    string? ShortDescription,
    string? DescriptionHtml,
    SaleUnit SaleUnit,
    ProductPrice Price,
    decimal MinQuantity,
    decimal QuantityStep,
    int? WidthCm,
    string? Composition,
    string? UsageText,
    string? CareText,
    string? SeoTitle,
    string? SeoDescription,
    IReadOnlyList<MediaImage> Images,
    IReadOnlyList<ShopProductColor> Variants,
    IReadOnlyList<ShopProductCard> Related,
    ProductRating? Rating,
    ShopGarmentDetails? Garment)
{
    /// <summary>What a visitor can wait for; not sewing to measure, which is no size of its own.</summary>
    public IReadOnlyList<ShopProductColor> SoldOut { get; } =
        [.. Variants.Where(v => !v.IsAvailable && v.SizeName != SizeNames.MadeToMeasure)];
}

/// <param name="Id">The variant.</param>
/// <param name="Name">Null for the single variant of a product without colours.</param>
/// <param name="SizeName">Null for what has no sizes; <see cref="SizeNames.MadeToMeasure"/> for sewing to measure.</param>
/// <param name="Hex">As "#rrggbb".</param>
/// <param name="Available">The largest quantity that can be bought now; zero when it is sold out.</param>
/// <param name="Image">Of the product in this colour.</param>
public sealed record ShopProductColor(Guid Id, string? Name, string? SizeName, string? Hex, decimal Available, MediaImage? Image)
{
    public bool IsAvailable => Available > 0;
}

/// <summary>The home page of a shop. What is sold out is not on it.</summary>
/// <param name="HeroTitle">As the staff wrote it.</param>
/// <param name="HeroText">Below the title.</param>
/// <param name="HeroImage">Beside the title.</param>
/// <param name="Categories">In the order of the staff.</param>
/// <param name="OnSale">Cheaper than usual now, newest first.</param>
/// <param name="Featured">Chosen by the staff, newest first; none of <paramref name="OnSale"/>.</param>
/// <param name="Newest">None of the two before.</param>
/// <param name="Usages">What several of the products are for, the most frequent first.</param>
/// <param name="Sizes">Those that something can be bought in now, from the smallest.</param>
public sealed record ShopHome(
    string? HeroTitle,
    string? HeroText,
    MediaImage? HeroImage,
    IReadOnlyList<ShopCategoryCard> Categories,
    IReadOnlyList<ShopProductCard> OnSale,
    IReadOnlyList<ShopProductCard> Featured,
    IReadOnlyList<ShopProductCard> Newest,
    IReadOnlyList<string> Usages,
    IReadOnlyList<string> Sizes);

public enum ShopProductSort
{
    /// <summary>In a search, those with all words in the name come before the others.</summary>
    Newest,

    /// <summary>As the staff arranged them; within a category only.</summary>
    Arranged,

    PriceAscending,
    PriceDescending,
}
