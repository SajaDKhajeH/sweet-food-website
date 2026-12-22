using Orak.Modules.Shop.Services;

namespace Orak.Web.Public;

/// <summary>A page of products with its links.</summary>
/// <param name="Path">The address without a query.</param>
/// <param name="Sort">Null for the order the list has by itself.</param>
/// <param name="Page">Counted from 1.</param>
/// <param name="Products">Those of this page.</param>
internal sealed record ProductListModel(string Path, ShopProductSort? Sort, int Page, ShopProductCards Products)
{
    public int PageCount => PagesFor(Products.TotalCount);

    /// <summary>Another order shows the same products, so search engines keep the list in its own order.</summary>
    public string CanonicalPath => ShopAddress.List(Path, null, Sort is null ? Page : 1);

    /// <summary>The first page exists also without products.</summary>
    public static bool Exists(int page, ShopProductCards products) => page >= 1 && page <= Math.Max(1, PagesFor(products.TotalCount));

    private static int PagesFor(int count) => (count + ShopCatalogReader.PageSize - 1) / ShopCatalogReader.PageSize;
}
