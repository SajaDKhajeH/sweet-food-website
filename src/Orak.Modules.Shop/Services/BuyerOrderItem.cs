using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A row of "my orders".</summary>
/// <param name="AccessToken">Leads to the page of the order.</param>
/// <param name="ReferenceCode">For people.</param>
/// <param name="Status">Where it is now.</param>
/// <param name="PlacedAt">When it was made.</param>
/// <param name="TotalToman">With shipping.</param>
/// <param name="CanBePaid">It waits for a payment and its time is not over.</param>
/// <param name="TrackingCode">Of the parcel.</param>
/// <param name="Products">The names of the first lines.</param>
/// <param name="MoreLines">How many lines there are besides.</param>
public sealed record BuyerOrderItem(
    string AccessToken,
    string ReferenceCode,
    OrderStatus Status,
    DateTimeOffset PlacedAt,
    decimal TotalToman,
    bool CanBePaid,
    string? TrackingCode,
    IReadOnlyList<string> Products,
    int MoreLines);
