using Microsoft.AspNetCore.Components;
using MudBlazor;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;
using Orak.Web.Cms.Components.Shared;
using Orak.Web.Common;

namespace Orak.Web.Cms.Components.Pages.Shop;

public sealed partial class OrderView
{
    private OrderFile? _file;
    private string? _error;
    private bool _busy;

    [Parameter]
    public Guid Id { get; set; }

    private string Address => FaDigits.ToPersian(
        L["Public.Order.Address", _file!.Details.Province, _file.Details.City, _file.Details.Address]);

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        _error = null;
        var result = await OrderService.GetAsync(Id, CancellationToken.None);
        if (result.IsSuccess)
        {
            _file = result.Value;
        }
        else
        {
            (_file, _error) = (null, L[result.Error!.MessageKey]);
        }
    }

    private Task AdvanceAsync(OrderStatus to) => RunAsync(async () =>
    {
        switch (to)
        {
            case OrderStatus.Shipped:
                return await ShowAsync<ShipDialog>(
                    L["Cms.Order.ShipTitle", _file!.Details.ReferenceCode], new() { { d => d.Id, Id } }, L["Cms.Order.Changed"]);
            case OrderStatus.Delivered when !await ConfirmDialog.AskAsync(
                Dialogs, L["Cms.Order.Deliver"], L["Cms.Order.DeliverQuestion", _file!.Details.FullName], L["Cms.Order.Deliver"]):
                return false;
            default:
                // Finished even if the page is closed meanwhile: the user has pressed the button.
                return Tell(await OrderService.AdvanceAsync(Id, to, null, CancellationToken.None));
        }
    });

    private Task CorrectCodeAsync() => RunAsync(() => ShowAsync<TrackingCodeDialog>(
        L["Cms.Order.CorrectCode"],
        new() { { d => d.Id, Id }, { d => d.Code, _file!.Details.TrackingCode } },
        L["Cms.Order.CodeCorrected"]));

    private Task RefundAsync(OrderFilePayment payment) => RunAsync(() => ShowAsync<RefundDialog>(
        L["Cms.Order.RefundSave"],
        new() { { d => d.Id, payment.Id }, { d => d.AmountToman, payment.AmountToman } },
        L["Cms.Order.RefundSaved"]));

    private Task CancelAsync() => RunAsync(async () =>
    {
        var order = _file!.Details;
        var question = _file.PaidAt is null
            ? L["Cms.Order.CancelQuestion", order.ReferenceCode]
            : L["Cms.Order.CancelPaidQuestion", order.ReferenceCode, PersianNumber.Format(order.TotalToman)];
        return await ConfirmDialog.AskAsync(
                Dialogs, L["Cms.Order.Cancel"], question, L["Cms.Order.Cancel"], isDangerous: true, cancelText: L["Cms.Form.Back"])
            && Tell(await OrderService.CancelAsync(Id, CancellationToken.None));
    });

    private bool Tell(Result result)
    {
        Snackbar.Add(
            result.IsSuccess ? L["Cms.Order.Changed"].Value : L[result.Error!.MessageKey].Value,
            result.IsSuccess ? Severity.Success : Severity.Error);
        return true;
    }

    // The dialog does the work and shows what is wrong. Also after "cancel" the order is read again: it may be the
    // answer to a message that the order has changed meanwhile.
    private async Task<bool> ShowAsync<TDialog>(string title, DialogParameters<TDialog> parameters, string done)
        where TDialog : IComponent
    {
        var dialog = await Dialogs.ShowAsync<TDialog>(title, parameters, ActionDialog.Options);
        if (await dialog.Result is { Canceled: false })
        {
            Snackbar.Add(done, Severity.Success);
        }

        return true;
    }

    private async Task RunAsync(Func<Task<bool>> action)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        try
        {
            if (await action())
            {
                await LoadAsync();
                if (await OrderService.CountAsync(CancellationToken.None) is { IsSuccess: true } counts)
                {
                    Work.Report(counts.Value.NeedsAction);
                }
            }
        }
        finally
        {
            _busy = false;
        }
    }
}
