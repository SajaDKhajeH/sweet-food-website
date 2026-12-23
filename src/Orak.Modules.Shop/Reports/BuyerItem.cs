namespace Orak.Modules.Shop.Reports;

/// <param name="LastOrderId">The way to the page of the buyer: the mobile number stays out of addresses.</param>
/// <param name="Name">As written on that order.</param>
/// <param name="City">As written on that order.</param>
/// <param name="Mobile">Of the buyer.</param>
/// <param name="Orders">Paid and not cancelled.</param>
/// <param name="GoodsToman">For the goods of those, less what went back.</param>
/// <param name="LastPaidAt">Of the last one.</param>
public sealed record BuyerItem(
    Guid LastOrderId, string Name, string City, string Mobile, int Orders, decimal GoodsToman, DateTimeOffset LastPaidAt);
