using Orak.Modules.Shop.Domain;
using Orak.SharedKernel.Publishing;

namespace Orak.Modules.Shop.Services;

/// <summary>A line of the product list.</summary>
/// <param name="Id">The product.</param>
/// <param name="Name">Its name.</param>
/// <param name="CategoryName">The name of its category.</param>
/// <param name="Status">Whether visitors see it.</param>
/// <param name="PriceToman">For one unit.</param>
/// <param name="SaleUnit">The unit of the price and the stock.</param>
/// <param name="Stock">Of all active variants together.</param>
/// <param name="CoverMediaId">An image of the media module.</param>
public sealed record ShopProductItem(
    Guid Id,
    string Name,
    string CategoryName,
    PublishStatus Status,
    decimal PriceToman,
    SaleUnit SaleUnit,
    decimal Stock,
    Guid? CoverMediaId);

/// <summary>One page of the product list, with the number of products on all pages.</summary>
public sealed record ShopProductPage(IReadOnlyList<ShopProductItem> Items, int TotalCount);

/// <summary>What the product list shows; null means everything.</summary>
/// <param name="Search">Part of the name.</param>
/// <param name="CategoryId">The category.</param>
/// <param name="Status">Whether visitors see it.</param>
/// <param name="OnlySoldOut">Nothing is left of any colour that can be chosen.</param>
public sealed record ShopProductFilter(
    string? Search = null, Guid? CategoryId = null, PublishStatus? Status = null, bool OnlySoldOut = false);
