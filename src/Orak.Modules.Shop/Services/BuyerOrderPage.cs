namespace Orak.Modules.Shop.Services;

/// <param name="Items">The newest first.</param>
/// <param name="Filter">Which orders these are.</param>
/// <param name="Number">Of the page, from 1.</param>
/// <param name="PageCount">At least 1.</param>
/// <param name="TotalCount">Of all orders of the buyer, whatever the filter.</param>
public sealed record BuyerOrderPage(
    IReadOnlyList<BuyerOrderItem> Items, BuyerOrderFilter Filter, int Number, int PageCount, int TotalCount);
