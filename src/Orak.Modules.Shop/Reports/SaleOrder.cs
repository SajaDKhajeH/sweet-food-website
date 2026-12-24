using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Reports;

/// <summary>What the reports need of an order.</summary>
internal sealed record SaleOrder(
    Guid Id,
    string ReferenceCode,
    OrderSource Source,
    string Province,
    string City,
    string ShippingMethodName,
    DateTimeOffset? PaidAt,
    decimal ItemsTotalRial,
    decimal DiscountRial,
    decimal ShippingPriceRial,
    decimal TotalRial,
    decimal KeptRial,
    IReadOnlyList<SaleOrderLine> Lines);
