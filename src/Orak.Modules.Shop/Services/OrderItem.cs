using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A row of the order list.</summary>
/// <param name="LineCount">How many different things were ordered.</param>
public sealed record OrderItem(
    Guid Id,
    string ReferenceCode,
    OrderStatus Status,
    bool IsRefundDue,
    string FullName,
    string City,
    string ShippingMethodName,
    int LineCount,
    decimal TotalToman,
    DateTimeOffset PlacedAt);
