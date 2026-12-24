using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A row of the order list.</summary>
/// <param name="IsPaymentUnclear">Somebody has to look a payment up at the gateway.</param>
/// <param name="LineCount">How many different things were ordered.</param>
/// <param name="RestToman">What the buyer owes now after a deposit.</param>
public sealed record OrderItem(
    Guid Id,
    string ReferenceCode,
    OrderStatus Status,
    bool IsRefundDue,
    bool IsPaymentUnclear,
    OrderSource Source,
    string FullName,
    string City,
    string ShippingMethodName,
    int LineCount,
    decimal TotalToman,
    DateTimeOffset PlacedAt,
    decimal RestToman);
