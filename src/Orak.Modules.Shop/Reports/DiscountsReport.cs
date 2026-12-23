namespace Orak.Modules.Shop.Reports;

/// <summary>What the discounts of a time gave away and what was sold with them.</summary>
/// <param name="Range">When the orders were paid.</param>
/// <param name="Items">The largest sales first.</param>
/// <param name="Orders">All that were paid, with a discount or without.</param>
/// <param name="DiscountedOrders">Those with one or more.</param>
/// <param name="GivenToman">What all discounts took off together.</param>
public sealed record DiscountsReport(
    ReportRange Range, IReadOnlyList<DiscountsReportItem> Items, int Orders, int DiscountedOrders, decimal GivenToman);
