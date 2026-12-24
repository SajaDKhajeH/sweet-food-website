namespace Orak.Modules.Shop.Services;

/// <summary>An order with everything a bookkeeper or an archive needs.</summary>
/// <param name="Order">What the list of orders shows.</param>
/// <param name="Mobile">Of the buyer; empty when it is not known.</param>
/// <param name="Province">Of the recipient.</param>
/// <param name="Address">Of the recipient.</param>
/// <param name="PostalCode">Of the recipient.</param>
/// <param name="PaidAt">Null when it was not paid.</param>
/// <param name="GoodsToman">For the goods, before <paramref name="DiscountToman"/>.</param>
/// <param name="DiscountToman">Off the whole order.</param>
/// <param name="DiscountName">The code or the name of the discount of the cart; null without one.</param>
/// <param name="ShippingToman">For the shipping.</param>
/// <param name="ReturnedToman">What goes back to the buyer for returned goods.</param>
/// <param name="KeptToman">Of an order that was cancelled, what the shop kept for its work.</param>
/// <param name="TrackingCode">Of the parcel.</param>
/// <param name="Lines">The goods.</param>
public sealed record ExportedOrder(
    OrderItem Order,
    string Mobile,
    string Province,
    string Address,
    string PostalCode,
    DateTimeOffset? PaidAt,
    decimal GoodsToman,
    decimal DiscountToman,
    string? DiscountName,
    decimal ShippingToman,
    decimal ReturnedToman,
    decimal KeptToman,
    string? TrackingCode,
    IReadOnlyList<OrderDetailsLine> Lines);
