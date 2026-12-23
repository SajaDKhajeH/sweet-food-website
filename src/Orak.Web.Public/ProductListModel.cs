using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public;

/// <summary>A page of products with its links and the form that filters it.</summary>
/// <param name="Path">The address without a query.</param>
/// <param name="Query">What the visitor asked for.</param>
/// <param name="Page">Counted from 1.</param>
/// <param name="Products">Those of this page.</param>
/// <param name="Options">What the form offers.</param>
internal sealed record ProductListModel(
    string Path, ProductListQuery Query, int Page, ShopProductCards Products, ShopCatalogOptions Options)
{
    /// <summary>To choose from; none on the page of a category.</summary>
    public IReadOnlyList<ShopCategoryCard> Categories { get; init; } = [];

    /// <summary>Whether the staff chose the order the list has by itself; otherwise it begins with the newest.</summary>
    public bool IsArranged { get; init; }

    public int PageCount => PagesFor(Products.TotalCount);

    /// <summary>Another order shows the same products, so search engines keep the list in its own order.</summary>
    public string CanonicalPath => ShopAddress.List(Path, ProductListQuery.None, Query.Sort is null ? Page : 1);

    /// <summary>The first page exists also without products.</summary>
    public static bool Exists(int page, ShopProductCards products) => page >= 1 && page <= Math.Max(1, PagesFor(products.TotalCount));

    /// <summary>For the search box of the layout; null on every page but a list.</summary>
    public static string? SearchIn(ViewDataDictionary viewData) => viewData[nameof(SearchIn)] as string;

    /// <inheritdoc cref="SearchIn"/>
    public void AddSearchTo(ViewDataDictionary viewData) => viewData[nameof(SearchIn)] = Query.Search;

    private static int PagesFor(int count) => (count + ShopCatalogReader.PageSize - 1) / ShopCatalogReader.PageSize;
}
