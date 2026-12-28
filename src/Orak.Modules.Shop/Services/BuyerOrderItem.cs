using Orak.Modules.Media.Services;

namespace Orak.Modules.Shop.Services;

/// <summary>A row of "my orders".</summary>
/// <param name="AccessToken">Leads to the page of the order.</param>
/// <param name="ReferenceCode">For people.</param>
/// <param name="State">Where it is now.</param>
/// <param name="PlacedAt">When it was made.</param>
/// <param name="TotalToman">With shipping.</param>
/// <param name="TrackingCode">Of the parcel.</param>
/// <param name="Products">The names of the first lines.</param>
/// <param name="MoreLines">How many lines there are besides.</param>
/// <param name="Images">Of the first products that have one.</param>
/// <param name="AsksForReview">Something of it arrived and has no review yet.</param>
public sealed record BuyerOrderItem(
    string AccessToken,
    string ReferenceCode,
    BuyerOrderState State,
    DateTimeOffset PlacedAt,
    decimal TotalToman,
    string? TrackingCode,
    IReadOnlyList<GoodsName> Products,
    int MoreLines,
    IReadOnlyList<MediaImage> Images,
    bool AsksForReview);
