using Microsoft.AspNetCore.Components;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Pages.Shop;

/// <summary>The filter lives in the address, so that "back" from an order returns to the same list.</summary>
public sealed partial class Orders
{
    private OrderPage? _orders;
    private string? _error;
    private bool _loading;
    private bool _stale;

    [SupplyParameterFromQuery(Name = "q")]
    public string? Search { get; set; }

    [SupplyParameterFromQuery(Name = "status")]
    public int? Status { get; set; }

    [SupplyParameterFromQuery(Name = "period")]
    public int? Period { get; set; }

    [SupplyParameterFromQuery(Name = "page")]
    public int? PageNumber { get; set; }

    private OrderStatus? ChosenStatus =>
        Status is { } status && Enum.IsDefined((OrderStatus)status) ? (OrderStatus)status : null;

    private OrderPeriod ChosenPeriod =>
        Period is { } period && Enum.IsDefined((OrderPeriod)period) ? (OrderPeriod)period : OrderPeriod.All;

    private bool IsFiltered =>
        !string.IsNullOrWhiteSpace(Search) || ChosenStatus is not null || ChosenPeriod != OrderPeriod.All;

    private int PageCount => (_orders!.TotalCount + OrderService.PageSize - 1) / OrderService.PageSize;

    protected override async Task OnParametersSetAsync()
    {
        // The address can change while the last list is still being read, and the database context does one thing at
        // a time. The call that is under way then reads once more.
        _stale = true;
        if (_loading)
        {
            return;
        }

        _loading = true;
        try
        {
            while (_stale)
            {
                _stale = false;
                var filter = new OrderFilter(Search, ChosenStatus, ChosenPeriod);
                var orders = await OrderService.ListAsync(filter, PageNumber ?? 1, CancellationToken.None);
                if (orders.IsSuccess)
                {
                    _orders = orders.Value;
                }
                else
                {
                    _error = L[orders.Error!.MessageKey];
                }
            }
        }
        finally
        {
            _loading = false;
        }
    }

    private void Show(string? search, int? status, int? period, int page) =>
        Navigation.NavigateTo(
            Navigation.GetUriWithQueryParameters(new Dictionary<string, object?>
            {
                ["q"] = string.IsNullOrWhiteSpace(search) ? null : search,
                ["status"] = status,
                ["period"] = period is null or (int)OrderPeriod.All ? null : period,
                ["page"] = page > 1 ? page : null,
            }),
            replace: true);

    private string StatusName(OrderStatus? status) =>
        status is { } value ? OrderStatusNames.For(L, value) : L["Cms.List.All"];

    private string PeriodName(OrderPeriod period) => period switch
    {
        OrderPeriod.Today => L["Cms.Orders.Today"],
        OrderPeriod.Week => L["Cms.Orders.Week"],
        OrderPeriod.Month => L["Cms.Orders.Month"],
        _ => L["Cms.List.All"],
    };
}
