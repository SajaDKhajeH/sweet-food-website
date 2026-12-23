using Microsoft.AspNetCore.Components;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;

namespace Orak.Web.Cms.Components.Pages.Shop;

/// <summary>The orders by what has to be done with them; a search looks in all of them.</summary>
public sealed partial class Orders
{
    private OrderPage? _orders;
    private OrderCounts? _counts;
    private bool _isOpen;

    [SupplyParameterFromQuery(Name = "queue")]
    public int? Queue { get; set; }

    [SupplyParameterFromQuery(Name = "q")]
    public string? Search { get; set; }

    [SupplyParameterFromQuery(Name = "status")]
    public int? Status { get; set; }

    [SupplyParameterFromQuery(Name = "period")]
    public int? Period { get; set; }

    [SupplyParameterFromQuery(Name = "page")]
    public int? PageNumber { get; set; }

    protected override string Path => "/shop/orders";

    // Without anything in the address, what waits for the staff.
    private OrderQueue ChosenQueue => Queue switch
    {
        { } queue when Enum.IsDefined((OrderQueue)queue) => (OrderQueue)queue,
        _ when ChosenStatus is not null || !string.IsNullOrWhiteSpace(Search) => OrderQueue.All,
        _ => OrderQueue.NeedsAction,
    };

    private OrderStatus? ChosenStatus =>
        Status is { } status && Enum.IsDefined((OrderStatus)status) ? (OrderStatus)status : null;

    private OrderPeriod ChosenPeriod =>
        Period is { } period && Enum.IsDefined((OrderPeriod)period) ? (OrderPeriod)period : OrderPeriod.All;

    private int ActiveFilters => (ChosenStatus is null ? 0 : 1) + (ChosenPeriod == OrderPeriod.All ? 0 : 1);

    private bool IsFiltered => !string.IsNullOrWhiteSpace(Search) || ActiveFilters > 0;

    protected override async Task<Result> LoadAsync()
    {
        var counts = await OrderService.CountAsync(CancellationToken.None);
        if (!counts.IsSuccess)
        {
            return counts;
        }

        var filter = new OrderFilter(Search, ChosenStatus, ChosenPeriod, ChosenQueue);
        var orders = await OrderService.ListAsync(filter, PageNumber ?? 1, CancellationToken.None);
        if (!orders.IsSuccess)
        {
            return orders;
        }

        if (counts.Value.Total == 0)
        {
            _isOpen = await OrderService.IsTakingOrdersAsync(CancellationToken.None);
        }

        (_counts, _orders) = (counts.Value, orders.Value);
        Work.Report(_counts.NeedsAction);
        return Result.Success();
    }

    private static string AddressOf(OrderQueue queue) =>
        queue == OrderQueue.NeedsAction ? "/shop/orders" : $"/shop/orders?queue={(int)queue}";

    // Somebody who looks for one order does not care how far it is.
    private void ShowFilter(string? search, int? status, int? period) => Show(new Dictionary<string, object?>
    {
        ["queue"] = search != Search ? (int)OrderQueue.All : Queue,
        ["q"] = NullIfEmpty(search),
        ["status"] = status,
        ["period"] = period,
        ["page"] = null,
    });

    private void ShowPeriod(OrderPeriod period) =>
        ShowFilter(Search, Status, period == OrderPeriod.All ? null : (int)period);

    private string PeriodName(OrderPeriod period) => period switch
    {
        OrderPeriod.Today => L["Cms.Orders.Today"],
        OrderPeriod.Week => L["Cms.Orders.Week"],
        OrderPeriod.Month => L["Cms.Orders.Month"],
        _ => L["Cms.List.All"],
    };
}
