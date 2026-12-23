using MudBlazor;
using Orak.Modules.Identity.Services;
using Orak.SharedKernel.Results;
using Orak.Web.Cms.Components.Shared;

namespace Orak.Web.Cms.Components.Pages.Users;

public sealed partial class Users
{
    private IReadOnlyList<TenantUserItem>? _users;
    private string? _error;
    private bool _busy;

    protected override Task OnInitializedAsync() => LoadAsync();

    private static StatusTone ToneOf(TenantUserItem user) => user switch
    {
        { IsActive: false } => StatusTone.Off,
        { HasTemporaryPassword: true } => StatusTone.Waiting,
        _ => StatusTone.Done,
    };

    private string StateOf(TenantUserItem user) => user switch
    {
        { IsOwner: true } => L["Cms.Tenant.Owner"],
        { IsActive: false } => L["Cms.Users.Inactive"],
        { HasTemporaryPassword: true } => L["Cms.Users.TemporaryPassword"],
        _ => L["Cms.Users.Active"],
    };

    private async Task LoadAsync()
    {
        var result = await UserService.ListAsync(CancellationToken.None);
        if (result.IsSuccess)
        {
            _users = result.Value;
        }
        else
        {
            _error = L[result.Error!.MessageKey];
        }
    }

    private Task DeactivateAsync(TenantUserItem user) => RunAsync(
        L["Cms.Users.Deactivate"],
        L["Cms.Users.DeactivateQuestion", user.Name],
        () => UserService.DeactivateAsync(user.Id, CancellationToken.None),
        isDangerous: true);

    private Task ActivateAsync(TenantUserItem user) => RunAsync(
        L["Cms.Users.Activate"],
        L["Cms.Users.ActivateQuestion", user.Name],
        () => UserService.ActivateAsync(user.Id, CancellationToken.None));

    private async Task ResetAsync(TenantUserItem user)
    {
        string? password = null;
        await RunAsync(
            L["Cms.Users.Reset"],
            L["Cms.Users.ResetQuestion", user.Name],
            async () =>
            {
                var result = await UserService.ResetPasswordAsync(user.Id, CancellationToken.None);
                password = result.IsSuccess ? result.Value : null;
                return result;
            });
        if (password is not null)
        {
            await Dialogs.ShowAsync<OneTimePasswordDialog>(
                L["Cms.Users.ResetDone", user.Name],
                new DialogParameters<OneTimePasswordDialog> { { d => d.Mobile, user.Mobile }, { d => d.Password, password } },
                OneTimePasswordDialog.Options);
        }
    }

    private async Task RunAsync(string title, string question, Func<Task<Result>> action, bool isDangerous = false)
    {
        if (_busy)
        {
            return;
        }

        using var progress = Progress.Start(covers: true);
        _busy = true;
        try
        {
            if (!await ConfirmDialog.AskAsync(Dialogs, title, question, title, isDangerous))
            {
                return;
            }

            // Finished even if the page is closed meanwhile: the user has pressed the button.
            var result = await action();
            if (result.IsSuccess)
            {
                Snackbar.Add(L["Cms.Users.Changed"].Value, Severity.Success);
            }
            else
            {
                Snackbar.Add(L[result.Error!.MessageKey].Value, Severity.Error);
            }

            await LoadAsync();
        }
        finally
        {
            _busy = false;
        }
    }
}
