using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A review as the buyer sees it who wrote it.</summary>
/// <param name="Status">Whether visitors see it.</param>
/// <param name="Rating">1 to 5.</param>
/// <param name="Fit">Only of what has a size.</param>
/// <param name="Text">With line breaks.</param>
/// <param name="DisplayName">Null for no name.</param>
/// <param name="RejectReason">Exactly while it is rejected.</param>
public sealed record OwnReview(
    ReviewStatus Status, int Rating, ReviewFit? Fit, string? Text, string? DisplayName, ReviewRejectReason? RejectReason);
