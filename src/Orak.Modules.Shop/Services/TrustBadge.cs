namespace Orak.Modules.Shop.Services;

/// <summary>Names the shop at e-Namad (SHOP.md §7).</summary>
/// <param name="Id">Digits.</param>
/// <param name="Code">Latin letters, digits and hyphens.</param>
public sealed record TrustBadge(string Id, string Code);
