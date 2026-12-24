using Microsoft.AspNetCore.Components;
using MudBlazor;
using Orak.Modules.Studio.Domain;
using Orak.Modules.Studio.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;
using Orak.Web.Cms.Components.Shared;

namespace Orak.Web.Cms.Components.Pages.Studio;

public sealed partial class RequestView
{
    private static readonly DialogOptions WideDialog = ActionDialog.Options with { MaxWidth = MaxWidth.Small };

    private StudioRequestFile? _file;
    private string? _error;
    private bool _busy;

    [Parameter]
    public Guid Id { get; set; }

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        _error = null;
        var result = await RequestService.GetAsync(Id, CancellationToken.None);
        (_file, _error) = result.IsSuccess ? (result.Value, (string?)null) : (null, L[result.Error!.MessageKey].Value);
    }

    private Task CreateLinkAsync() => RunAsync(() => ShowAsync<ViewingLinkDialog>(
        L["Cms.Requests.SendFilms"], new() { { d => d.Request, _file! } }, L["Cms.Requests.LinkCreated"], WideDialog));

    private Task ExtendAsync(StudioRequestLink link) => RunAsync(() => ShowAsync<ExtendLinkDialog>(
        L["Cms.Requests.ExtendLink"], new() { { d => d.Request, _file! }, { d => d.LinkId, link.Id } }, L["Cms.Form.Saved"]));

    private Task RevokeAsync(StudioRequestLink link) => RunAsync(async () =>
        await ConfirmDialog.AskAsync(
            Dialogs, L["Cms.Requests.RevokeLink"], L["Cms.Requests.RevokeQuestion"], L["Cms.Requests.RevokeLink"], isDangerous: true)
        && Tell(await LinkService.RevokeAsync(Id, link.Id, _file!.Version, CancellationToken.None)));

    private Task MoveAsync(StudioRequestStatus to) => RunAsync(async () =>
    {
        if (to is StudioRequestStatus.Won or StudioRequestStatus.Lost)
        {
            return await ShowAsync<MoveRequestDialog>(
                StudioTexts.MoveTo(L, to), new() { { d => d.Request, _file! }, { d => d.To, to } }, L["Cms.Form.Saved"]);
        }

        // Finished even if the page is closed meanwhile: the user has pressed the button.
        return Tell(await RequestService.MoveAsync(Id, to, null, _file!.Version, CancellationToken.None));
    });

    private Task AssignAsync() => RunAsync(() => ShowAsync<AssignDialog>(
        L["Cms.Requests.Assign"], new() { { d => d.Request, _file! } }, L["Cms.Form.Saved"]));

    private Task FollowUpAsync() => RunAsync(() => ShowAsync<FollowUpDialog>(
        L["Cms.Requests.FollowUp"], new() { { d => d.Request, _file! } }, L["Cms.Form.Saved"]));

    private Task CorrectAsync() => RunAsync(() => ShowAsync<ContactDialog>(
        L["Cms.Requests.Correct"], new() { { d => d.Request, _file! } }, L["Cms.Form.Saved"]));

    private Task AddNoteAsync() => RunAsync(() => ShowAsync<RequestNoteDialog>(
        L["Cms.Order.NoteAdd"], new() { { d => d.Id, Id } }, L["Cms.Form.Saved"]));

    private Task SendToAutomationAsync() => RunAsync(async () =>
        Tell(await RequestService.SendToAutomationAsync(Id, _file!.Version, CancellationToken.None)));

    private Task RetryAsync(StudioMessage message) => RunAsync(async () =>
        Tell(await RequestService.RetryMessageAsync(Id, message.Id, CancellationToken.None)));

    private async Task DeleteAsync()
    {
        if (_busy || !await ConfirmDialog.AskAsync(
            Dialogs, L["Cms.Requests.Delete"], L["Cms.Requests.DeleteQuestion", _file!.FullName], L["Cms.Form.Delete"], isDangerous: true))
        {
            return;
        }

        var result = await RequestService.DeleteAsync(Id, CancellationToken.None);
        Snackbar.Add(
            result.IsSuccess ? L["Cms.Form.Deleted"].Value : L[result.Error!.MessageKey].Value, result.IsSuccess ? Severity.Success : Severity.Error);
        if (result.IsSuccess)
        {
            Navigation.NavigateTo(Lists.Of("/studio/requests"));
        }
    }

    private string StateOf(StudioRequestLink link) => link switch
    {
        { RevokedAt: not null } => L["Cms.Requests.LinkState.Revoked"],
        { IsOver: true } => L["Cms.Requests.LinkState.Expired"],
        { OpenCount: > 0 } => L["Cms.Requests.LinkState.Opened"],
        _ => L["Cms.Requests.LinkState.NotOpened"],
    };

    private string? By(string? name) => name is null ? null : L["Cms.Order.EventBy", FaDigits.ToPersian(name)].Value;

    private bool Tell(Result result)
    {
        Snackbar.Add(
            result.IsSuccess ? L["Cms.Form.Saved"].Value : L[result.Error!.MessageKey].Value, result.IsSuccess ? Severity.Success : Severity.Error);
        return true;
    }

    // The dialog does the work and shows what is wrong. Also after "cancel" the request is read again: it may be the
    // answer to a message that it has changed meanwhile.
    private async Task<bool> ShowAsync<TDialog>(string title, DialogParameters<TDialog> parameters, string done, DialogOptions? options = null)
        where TDialog : IComponent
    {
        var dialog = await Dialogs.ShowAsync<TDialog>(title, parameters, options ?? ActionDialog.Options);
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
                if (await RequestService.CountOpenAsync(CancellationToken.None) is { IsSuccess: true } open)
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
