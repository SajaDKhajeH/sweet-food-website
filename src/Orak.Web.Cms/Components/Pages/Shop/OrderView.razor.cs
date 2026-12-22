using Microsoft.AspNetCore.Components;
using MudBlazor;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;

namespace Orak.Web.Cms.Components.Pages.Shop;

public sealed partial class OrderView
{
    private OrderFile? _file;
    private Dictionary<Guid, Refund> _refund = [];
    private string? _trackingCode;
    private string? _error;
    private string? _wrongField;
    private string? _fieldError;
    private bool _busy;

    [Parameter]
    public Guid Id { get; set; }

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        var result = await OrderService.GetAsync(Id, CancellationToken.None);
        if (!result.IsSuccess)
        {
            _error = L[result.Error!.MessageKey];
            return;
        }

        _refund = result.Value.Payments.ToDictionary(p => p.Id, _ => new Refund());
        _file = result.Value;
    }

    private Task AdvanceAsync(OrderStatus to) => RunAsync(() => OrderService.AdvanceAsync(Id, to, _trackingCode, CancellationToken.None));

    private Task RefundAsync(Guid payment) => RunAsync(() => OrderService.RecordRefundAsync(
        payment, _refund[payment].Reference, _refund[payment].Note, CancellationToken.None));

    private async Task CancelAsync()
    {
        var confirmed = await Dialogs.ShowMessageBoxAsync(
            L["Cms.Order.Cancel"],
            L["Cms.Order.CancelQuestion", _file!.Details.ReferenceCode],
            yesText: L["Cms.Order.CancelConfirm"],
            cancelText: L["Cms.Form.Back"]);
        if (confirmed == true)
        {
            await RunAsync(() => OrderService.CancelAsync(Id, CancellationToken.None));
        }
    }

    private async Task RunAsync(Func<Task<Result>> action)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        _wrongField = _fieldError = null;
        try
        {
            // Finished even if the page is closed meanwhile: the user has pressed the button.
            var result = await action();
            if (result.IsSuccess)
            {
                Snackbar.Add(L["Cms.Order.Changed"].Value, Severity.Success);
            }
            else
            {
                _fieldError = L[result.Error!.MessageKey];
                _wrongField = result.Error.Details?.GetValueOrDefault(OrderService.ErrorField);
                Snackbar.Add(_fieldError, Severity.Error);
            }

            // What was typed stays when only that was wrong.
            if (_wrongField is null)
            {
                await LoadAsync();
            }
        }
        finally
        {
            _busy = false;
        }
    }

    private bool IsWrong(string field) => _wrongField == field;

    private sealed class Refund
    {
        public string? Reference { get; set; }

        public string? Note { get; set; }
    }
}
