namespace Orak.Modules.Shop.Domain;

/// <summary>The transitions are in SHOP.md §4.</summary>
public enum OrderStatus
{
    /// <summary>The stock is reserved until <c>ReservedUntil</c>.</summary>
    PendingPayment = 1,

    Paid = 2,
    Preparing = 3,
    Shipped = 4,
    Delivered = 5,
    Cancelled = 6,

    /// <summary>Not paid in time; the stock was returned.</summary>
    Expired = 7,
}
