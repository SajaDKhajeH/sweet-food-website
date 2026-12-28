using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A review as the staff decides about it.</summary>
/// <param name="Id">Of the review.</param>
/// <param name="ProductId">Of the product.</param>
/// <param name="ProductName">As it was bought.</param>
/// <param name="ColorName">What was bought.</param>
/// <param name="SizeName">What was bought.</param>
/// <param name="OrderId">Of the order.</param>
/// <param name="OrderCode">For people.</param>
/// <param name="Rating">1 to 5.</param>
/// <param name="Name">As the buyer wants to be called; null for no name.</param>
/// <param name="Fit">Only of what has a size.</param>
/// <param name="Text">With line breaks.</param>
/// <param name="Status">Whether visitors see it.</param>
/// <param name="RejectReason">Exactly while it is rejected.</param>
/// <param name="Reply">Of the shop.</param>
/// <param name="WrittenAt">By the buyer.</param>
/// <param name="Version">What was looked at; a decision is about nothing else.</param>
public sealed record ReviewItem(
    Guid Id,
    Guid ProductId,
    string ProductName,
    string? ColorName,
    string? SizeName,
    Guid OrderId,
    string OrderCode,
    int Rating,
    string? Name,
    ReviewFit? Fit,
    string? Text,
    ReviewStatus Status,
    ReviewRejectReason? RejectReason,
    string? Reply,
    DateTimeOffset WrittenAt,
    byte[] Version);
