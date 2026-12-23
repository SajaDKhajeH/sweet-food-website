using Microsoft.AspNetCore.Components;
using MudBlazor;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Web.Cms.Components.Pages.Shop;

/// <summary>The orders by what has to be done with them; a search looks in all of them.</summary>
public sealed partial class Orders
{
    private OrderPage? _orders;
    private OrderCounts? _counts;
    private readonly HashSet<Guid> _chosen = [];
    private bool _isOpen;
    private bool _isPreparing;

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

    private OrderFilter Filter => OrderFilterQuery.Read(Search, Status, Period, Queue);

    private OrderQueue ChosenQueue => Filter.Queue;

    private OrderStatus? ChosenStatus => Filter.Status;

    private OrderPeriod ChosenPeriod => Filter.Period;

    private int ActiveFilters => (ChosenStatus is null ? 0 : 1) + (ChosenPeriod == OrderPeriod.All ? 0 : 1);

    private bool IsFiltered => !string.IsNullOrWhiteSpace(Search) || ActiveFilters > 0;

    private IReadOnlyList<OrderItem> Choosable => [.. _orders!.Items.Where(OrderTable.CanBeChosen)];

    private IReadOnlyList<Guid> ToPrepare =>
        [.. _orders!.Items.Where(o => o.Status == OrderStatus.Paid && _chosen.Contains(o.Id)).Select(o => o.Id)];

    protected override async Task<Result> LoadAsync()
    {
        var counts = await OrderService.CountAsync(CancellationToken.None);
        if (!counts.IsSuccess)
        {
            return counts;
        }

        var orders = await OrderService.ListAsync(Filter, PageNumber ?? 1, CancellationToken.None);
        if (!orders.IsSuccess)
        {
            return orders;
        }

        if (counts.Value.Total == 0)
        {
            _isOpen = await OrderService.IsTakingOrdersAsync(CancellationToken.None);
        }

        (_counts, _orders) = (counts.Value, orders.Value);

        // Nothing stays ticked that is not on the screen.
        _chosen.IntersectWith(Choosable.Select(o => o.Id));
        Work.Report(_counts.NeedsAction);
        return Result.Success();
    }

    private void ChooseAll()
    {
        if (_chosen.Count == Choosable.Count)
        {
            _chosen.Clear();
        }
        else
        {
            _chosen.UnionWith(Choosable.Select(o => o.Id));
        }
    }

    private async Task PrepareAsync()
    {
        if (_isPreparing)
        {
            return;
        }

        _isPreparing = true;
        try
        {
            var wanted = ToPrepare;

            // Finished even if the page is closed meanwhile: the user has pressed the button.
            Result<int>? prepared = null;
            if (await TryUseDatabaseAsync(async () => prepared = await OrderService.PrepareAsync(wanted, CancellationToken.None), covers: true))
            {
                var (text, severity) = prepared! switch
                {
                    { IsSuccess: false } failed => (L[failed.Error!.MessageKey].Value, Severity.Error),
                    { Value: var done } when done < wanted.Count =>
                        (L["Cms.Orders.PreparedSome", FaDigits.ToPersian(done), FaDigits.ToPersian(wanted.Count - done)].Value, Severity.Warning),
                    { Value: var done } => (L["Cms.Orders.Prepared", FaDigits.ToPersian(done)].Value, Severity.Success),
                };
                Snackbar.Add(text, severity);
                await ReloadAsync();
            }
        }
        finally
        {
            _isPreparing = false;
        }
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
