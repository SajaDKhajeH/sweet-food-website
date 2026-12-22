using Microsoft.AspNetCore.Components;
using MudBlazor;
using Orak.Modules.Identity.Services;
using Orak.Modules.Platform.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;

namespace Orak.Web.Cms.Components.Pages.Platform;

public sealed partial class TenantView
{
    private TenantFile? _tenant;
    private IReadOnlyList<OwnerContact> _owners = [];
    private string? _name;
    private string? _reason;
    private string? _error;
    private string? _fieldError;
    private Wrong _wrong;
    private bool _busy;

    private enum Wrong
    {
        Nothing,
        Name,
        Reason,
    }

    [Parameter]
    public Guid Id { get; set; }

    private string StatusHelp => _tenant!.Status switch
    {
        TenantStatus.PendingSetup => L["Cms.Tenant.PendingSetupHelp"],
        TenantStatus.Active => L["Cms.Tenant.ActiveHelp"],
        TenantStatus.Suspended => L["Cms.Tenant.SuspendedHelp"],
        _ => L["Cms.Tenant.ArchivedHelp"],
    };

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        var tenant = await TenantQueries.GetAsync(Id, CancellationToken.None);
        if (!tenant.IsSuccess)
        {
            _error = L[tenant.Error!.MessageKey];
            return;
        }

        var owners = await Users.ListOwnersAsync(Id, CancellationToken.None);
        _owners = owners.IsSuccess ? owners.Value : [];
        _tenant = tenant.Value;
        _name = _tenant.Name;
        _reason = null;
    }

    private Task SuspendAsync() => ConfirmAsync(
        L["Cms.Tenant.Suspend"],
        L["Cms.Tenant.SuspendQuestion", _tenant!.Name],
        () => Management.SuspendAsync(Id, _reason, CancellationToken.None));

    private Task ArchiveAsync() => ConfirmAsync(
        L["Cms.Tenant.Archive"],
        L["Cms.Tenant.ArchiveQuestion", _tenant!.Name],
        () => Management.ArchiveAsync(Id, _reason, CancellationToken.None));

    private async Task ConfirmAsync(string title, string question, Func<Task<Result>> action)
    {
        // Without a reason it is refused anyway, so that is said first.
        var confirmed = string.IsNullOrWhiteSpace(_reason) ? true : await Dialogs.ShowMessageBoxAsync(title, question, yesText: title, cancelText: L["Cms.Form.Cancel"]);
        if (confirmed == true)
        {
            await RunAsync(action);
        }
    }

    private async Task RunAsync(Func<Task<Result>> action)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        _wrong = Wrong.Nothing;
        try
        {
            // Finished even if the page is closed meanwhile: the user has pressed the button.
            var result = await action();
            if (result.IsSuccess)
            {
                Snackbar.Add(L["Cms.Tenant.Changed"].Value, Severity.Success);
            }
            else
            {
                _fieldError = L[result.Error!.MessageKey];
                _wrong = result.Error.Code switch
                {
                    "platform.tenant.name_required" or "platform.tenant.name_too_long" => Wrong.Name,
                    "platform.tenant.reason_required" or "platform.tenant.reason_too_long" => Wrong.Reason,
                    _ => Wrong.Nothing,
                };
                Snackbar.Add(_fieldError, Severity.Error);
            }

            // What was typed stays when only that was wrong.
            if (_wrong == Wrong.Nothing)
            {
                await LoadAsync();
            }
        }
        finally
        {
            _busy = false;
        }
    }
}
