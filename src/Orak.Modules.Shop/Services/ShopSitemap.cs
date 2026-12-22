namespace Orak.Modules.Shop.Services;

/// <summary>What of a shop search engines should know about.</summary>
public sealed record ShopSitemap(
    IReadOnlyList<ShopSitemapEntry> Categories,
    IReadOnlyList<ShopSitemapEntry> Products,
    IReadOnlyList<ShopSitemapEntry> Pages);
