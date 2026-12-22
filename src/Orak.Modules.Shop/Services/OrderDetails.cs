using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>An order as its buyer sees it. The mobile number is masked: the link may be forwarded.</summary>
/// <param name="CanBePaid">It waits for a payment and its time is not over.</param>
/// <param name="IsRefundDue">Money arrived that the shop has to give back.</param>
public sealed record OrderDetails(
    string ReferenceCode,
    OrderStatus Status,
    DateTimeOffset PlacedAt,
    DateTimeOffset ReservedUntil,
    bool CanBePaid,
    bool IsRefundDue,
    string FullName,
    string MaskedMobile,
    string Province,
    string City,
    string Address,
    string PostalCode,
    string? BuyerNote,
    string ShippingMethodName,
    decimal ShippingPriceToman,
    bool IsShippingPaidToCarrier,
    decimal ItemsTotalToman,
    decimal TotalToman,
    IReadOnlyList<OrderDetailsLine> Lines);
