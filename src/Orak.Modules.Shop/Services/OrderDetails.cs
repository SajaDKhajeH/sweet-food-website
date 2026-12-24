using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>An order as its buyer sees it. The mobile number is masked: the link may be forwarded.</summary>
/// <param name="ItemsTotalToman">The lines together, before <see cref="DiscountToman"/>.</param>
/// <param name="CanBePaid">It waits for a payment and its time is not over.</param>
public sealed record OrderDetails(
    string ReferenceCode,
    OrderStatus Status,
    DateTimeOffset PlacedAt,
    DateTimeOffset ReservedUntil,
    bool CanBePaid,
    string? TrackingCode,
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
    IReadOnlyList<OrderDetailsLine> Lines)
{
    /// <summary>What the goods would have cost without a discount.</summary>
    public decimal ListTotalToman { get; } = Lines.Sum(l => SaleQuantity.TotalToman(l.ListPriceToman, l.Quantity));

    /// <summary>Off all goods together, by <see cref="DiscountCode"/> or else by <see cref="CartDiscountName"/>.</summary>
    public decimal DiscountToman { get; init; }

    /// <summary>The code that was used, also when it only made the shipping free.</summary>
    public string? DiscountCode { get; init; }

    public string? CartDiscountName { get; init; }

    /// <summary>What is paid after the deposit, as long as it is not (ADR-0026).</summary>
    public decimal RestToman { get; init; }

    /// <summary>The rest is owed now: the deposit is paid, and the order was not cancelled.</summary>
    public bool OwesRest { get; init; }

    /// <summary>Of an order that was cancelled, what the shop kept for its work.</summary>
    public decimal KeptToman { get; init; }

    /// <summary>What makes it a paid order.</summary>
    public decimal FirstPaymentToman => TotalToman - RestToman;

    /// <summary>What the code took off the shipping.</summary>
    public decimal ShippingDiscountToman { get; init; }

    public decimal SavedToman => ListTotalToman - ItemsTotalToman + DiscountToman + ShippingDiscountToman;
}
