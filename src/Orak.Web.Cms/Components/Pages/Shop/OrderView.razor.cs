using Microsoft.AspNetCore.Components;
using MudBlazor;
using Orak.Modules.Forms.Domain;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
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

    private string EarlierPurchases => _file!.EarlierPurchases == 0
        ? L["Cms.Buyers.EarlierNone"]
        : L["Cms.Buyers.Times", FaDigits.ToPersian(_file.EarlierPurchases)];

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        _error = null;
        var result = await OrderService.GetAsync(Id, CancellationToken.None);
        if (result.IsSuccess)
        {
            _file = result.Value;
            await LoadSewingAsync();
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
                    L["Cms.Order.ShipTitle", _file!.Details.ReferenceCode], new()
                    {
                        { d => d.Id, Id },
                        { d => d.RestToman, _file.Details.OwesRest ? _file.Details.RestToman : 0 },
                        { d => d.Unfinished, Unfinished },
                    },
                    L["Cms.Order.Changed"]);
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
        new() { { d => d.Id, payment.Id }, { d => d.AmountToman, payment.RefundToman }, { d => d.Way, OrderTexts.RefundWay(L, payment.Gateway) } },
        L["Cms.Order.RefundSaved"]));

    /// <summary>For the money that is with the shop: neither a cancellation nor a return says which payment it came from.</summary>
    private string? WayBack => OrderTexts.RefundWay(
        L, _file!.Payments.Where(p => !p.IsRefundDue && p.RefundedAt is null).Select(p => p.Gateway));

    private Task RefundReturnAsync(OrderFileReturn back) => RunAsync(() => ShowAsync<ReturnRefundDialog>(
        L["Cms.Order.RefundSave"],
        new() { { d => d.Id, back.Id }, { d => d.AmountToman, back.RefundToman }, { d => d.Way, WayBack } },
        L["Cms.Order.RefundSaved"]));

    private Task RecordPaymentAsync() => RunAsync(() => ShowAsync<RecordPaymentDialog>(
        L["Cms.Order.RecordPayment"],
        new() { { d => d.Id, Id }, { d => d.AmountToman, _file!.Details.FirstPaymentToman } },
        L["Cms.Order.PaymentRecorded"]));

    private Task RecordRestAsync() => RunAsync(() => ShowAsync<RecordPaymentDialog>(
        L["Cms.Order.RecordRest"],
        new() { { d => d.Id, Id }, { d => d.AmountToman, _file!.Details.RestToman }, { d => d.IsRest, true } },
        L["Cms.Order.PaymentRecorded"]));

    private Task AskForRestAsync() => RunAsync(async () =>
    {
        if (!await ConfirmDialog.AskAsync(
                Dialogs,
                L["Cms.Order.AskForRest"],
                L["Cms.Order.AskForRestQuestion", FaDigits.ToPersian(_file!.Mobile), PersianNumber.Format(_file.Details.RestToman)],
                L["Cms.Order.AskForRestSend"]))
        {
            return false;
        }

        var result = await OrderService.AskForRestAsync(Id, CancellationToken.None);
        Snackbar.Add(
            result.IsSuccess ? L["Cms.Order.Message.Retried"].Value : L[result.Error!.MessageKey].Value,
            result.IsSuccess ? Severity.Success : Severity.Warning);
        return true;
    });

    private Task ReviewAsync(OrderFileAttempt attempt) => RunAsync(() => ShowAsync<PaymentReviewDialog>(
        L["Cms.Order.UnclearReviewed"], new() { { d => d.Id, attempt.Id } }, L["Cms.Form.Saved"]));

    // The answer of the gateway may pay the order, like any other one of its answers.
    private Task AskGatewayAsync(OrderFileAttempt attempt) => RunAsync(async () =>
    {
        var result = await ReviewService.AskAgainAsync(attempt.Id, CancellationToken.None);
        if (result.IsSuccess)
        {
            var isPaid = result.Value == PaymentOutcome.Succeeded;
            Snackbar.Add(isPaid ? L["Cms.Order.UnclearWasPaid"] : L["Cms.Order.UnclearWasNotPaid"], isPaid ? Severity.Success : Severity.Info);
        }
        else
        {
            Snackbar.Add(L[result.Error!.MessageKey], Severity.Warning);
        }

        return true;
    });

    private Task ChangeRecipientAsync() => RunAsync(() =>
    {
        var order = _file!.Details;
        var input = new RecipientInput
        {
            FullName = order.FullName,
            Mobile = _file.Mobile,
            Province = order.Province,
            City = order.City,
            Address = order.Address,
            PostalCode = order.PostalCode,
        };
        return ShowAsync<RecipientDialog>(
            L["Cms.Order.ChangeRecipient"], new() { { d => d.Id, Id }, { d => d.Input, input } }, L["Cms.Order.RecipientChanged"]);
    });

    private Task AddNoteAsync() => RunAsync(() => ShowAsync<NoteDialog>(
        L["Cms.Order.NoteAdd"], new() { { d => d.Id, Id } }, L["Cms.Form.Saved"]));

    private Task RetryMessageAsync(OrderFileMessage message) => RunAsync(async () =>
    {
        var result = await OrderService.RetryMessageAsync(Id, message.Id, CancellationToken.None);
        Snackbar.Add(
            result.IsSuccess ? L["Cms.Order.Message.Retried"].Value : L[result.Error!.MessageKey].Value,
            result.IsSuccess ? Severity.Success : Severity.Error);
        return true;
    });

    private Task CancelAsync() => RunAsync(async () =>
    {
        var order = _file!.Details;
        var refundable = _file.RefundableToman;

        // Work that is done for one buyer is lost to the shop; what lies on a shelf is not (ADR-0026).
        var canKeep = refundable > 0 && order.Lines.Any(l => l.SizeName == SizeNames.MadeToMeasure);
        var question = _file.PaidAt is null
            ? L["Cms.Order.CancelQuestion", order.ReferenceCode]
            : canKeep
                ? L["Cms.Order.CancelSewnQuestion", order.ReferenceCode, PersianNumber.Format(refundable)]
                : L["Cms.Order.CancelPaidQuestion", order.ReferenceCode, PersianNumber.Format(refundable)];
        return await ShowAsync<CancelDialog>(
            L["Cms.Order.Cancel"], new()
            {
                { d => d.Id, Id },
                { d => d.Question, question },
                { d => d.RefundableToman, canKeep ? refundable : null },
                { d => d.Way, WayBack },
            },
            L["Cms.Order.Changed"]);
    });

    private static string SourceIcon(OrderSource source) =>
        source == OrderSource.Phone ? Icons.Material.Filled.Phone : Icons.Material.Filled.Storefront;

    private static StatusTone ToneOf(OutboxStatus status) => status switch
    {
        OutboxStatus.Sent => StatusTone.Done,
        OutboxStatus.Failed => StatusTone.Problem,
        _ => StatusTone.Waiting,
    };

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

        using var progress = Progress.Start(covers: true);
        _busy = true;
        try
        {
            if (await action())
            {
                await LoadAsync();
                if (await OrderService.CountOpenAsync(CancellationToken.None) is { IsSuccess: true } open)
                {
                    Work.Report(open.Value);
                }
            }
        }
        finally
        {
            _busy = false;
        }
    }
}
