using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A review as every visitor sees it. Never with the number or the name of the recipient.</summary>
/// <param name="Rating">1 to 5.</param>
/// <param name="Name">As the buyer wants to be called; null for no name.</param>
/// <param name="WrittenAt">By the buyer.</param>
/// <param name="ColorName">What was bought.</param>
/// <param name="SizeName">What was bought. Never the measures.</param>
/// <param name="Fit">Only of what has a size.</param>
/// <param name="Text">With line breaks.</param>
/// <param name="Reply">Of the shop.</param>
public sealed record ShownReview(
    int Rating, string? Name, DateTimeOffset WrittenAt, string? ColorName, string? SizeName, ReviewFit? Fit, string? Text, string? Reply);
