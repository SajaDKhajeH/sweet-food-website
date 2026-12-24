namespace Orak.Modules.Shop.Services;

/// <summary>How the sewing of a garment goes, for its buyer. Who recorded it is never told.</summary>
/// <param name="ProductName">When it was ordered.</param>
/// <param name="ColorName">Null when the product has no colours.</param>
/// <param name="Steps">The latest first, at least one.</param>
public sealed record BuyerSewing(string ProductName, string? ColorName, IReadOnlyList<BuyerSewingStep> Steps);
