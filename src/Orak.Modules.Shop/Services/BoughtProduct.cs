using Orak.Modules.Media.Services;

namespace Orak.Modules.Shop.Services;

/// <summary>What the catalogue has today of something that was bought.</summary>
/// <param name="Slug">Null when visitors cannot open it any more.</param>
/// <param name="Image">Of the colour, or else of the product.</param>
public sealed record BoughtProduct(string? Slug, MediaImage? Image);
