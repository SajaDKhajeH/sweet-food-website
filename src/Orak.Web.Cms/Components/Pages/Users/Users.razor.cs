using MudBlazor;
using Orak.Modules.Identity.Services;
using Orak.SharedKernel.Results;

namespace Orak.Web.Cms.Components.Pages.Users;

public sealed partial class Users
{
    private IReadOnlyList<TenantUserItem>? _users;
    private (TenantUserItem User, string Password)? _reset;
    private string? _error;
    private bool _busy;

    protected override Task OnInitializedAsync() => LoadAsync();

    private static Color ColorOf(TenantUserItem user) => user switch
    {
        { IsOwner: true } => Color.Primary,
        { IsActive: false } => Color.Default,
        { HasTemporaryPassword: true } => Color.Warning,
        _ => Color.Success,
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
        () => UserService.DeactivateAsync(user.Id, CancellationToken.None));

    private Task ActivateAsync(TenantUserItem user) => RunAsync(
        L["Cms.Users.Activate"],
        L["Cms.Users.ActivateQuestion", user.Name],
        () => UserService.ActivateAsync(user.Id, CancellationToken.None));

    private Task ResetAsync(TenantUserItem user) => RunAsync(
        L["Cms.Users.Reset"],
        L["Cms.Users.ResetQuestion", user.Name],
        async () =>
        {
            var result = await UserService.ResetPasswordAsync(user.Id, CancellationToken.None);
            if (result.IsSuccess)
            {
                _reset = (user, result.Value);
            }

            return result;
        });

    private async Task RunAsync(string title, string question, Func<Task<Result>> action)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        try
        {
            if (await Dialogs.ShowMessageBoxAsync(title, question, yesText: title, cancelText: L["Cms.Form.Cancel"]) != true)
            {
                return;
            }

            // Finished even if the page is closed meanwhile: the user has pressed the button.
            _reset = null;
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
