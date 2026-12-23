using Orak.Modules.Shop.Services;

namespace Orak.Modules.Shop.Reports;

/// <summary>One buyer.</summary>
/// <param name="Name">As on the last order.</param>
/// <param name="Mobile">Of the buyer.</param>
/// <param name="Purchases">Paid and not cancelled.</param>
/// <param name="GoodsToman">For the goods of those, less what went back.</param>
/// <param name="FirstPaidAt">Null when nothing was bought yet.</param>
/// <param name="LastPaidAt">Null when nothing was bought yet.</param>
/// <param name="Orders">All orders with this number, paid or not, the newest first.</param>
/// <param name="TotalOrders">There can be more than are shown.</param>
public sealed record BuyerFile(
    string Name,
    string Mobile,
    int Purchases,
    decimal GoodsToman,
    DateTimeOffset? FirstPaidAt,
    DateTimeOffset? LastPaidAt,
    IReadOnlyList<OrderItem> Orders,
    int TotalOrders);
