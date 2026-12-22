namespace Orak.Modules.Shop.Services;

/// <param name="Slug">Its address.</param>
/// <param name="ChangedAt">When its text was last saved.</param>
public sealed record ShopSitemapEntry(string Slug, DateTimeOffset ChangedAt);
