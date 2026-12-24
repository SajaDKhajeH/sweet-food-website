using Microsoft.AspNetCore.Components;
using MudBlazor;
using Orak.Modules.Identity.Services;
using Orak.Modules.Platform.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;
using Orak.Web.Cms.Components.Pages.Users;
using Orak.Web.Cms.Components.Shared;

namespace Orak.Web.Cms.Components.Pages.Platform;

public sealed partial class TenantView
{
    private TenantFile? _tenant;
    private IReadOnlyList<OwnerContact> _owners = [];
    private string? _error;
    private bool _busy;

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
        _error = null;
        var tenant = await TenantQueries.GetAsync(Id, CancellationToken.None);
        if (!tenant.IsSuccess)
        {
            _error = L[tenant.Error!.MessageKey];
            return;
        }

        var owners = await Users.ListOwnersAsync(Id, CancellationToken.None);
        _owners = owners.IsSuccess ? owners.Value : [];
        _tenant = tenant.Value;
    }

    private Task ActivateAsync() => RunAsync(async () =>
    {
        // Finished even if the page is closed meanwhile: the user has pressed the button.
        return Tell(await Management.ActivateAsync(Id, CancellationToken.None));
    });

    private Task RenameAsync() => AskAsync(L["Cms.Tenant.Rename"], new()
    {
        { d => d.Question, L["Cms.Tenant.RenameHelp"] },
        { d => d.ConfirmText, L["Cms.Form.Save"] },
        { d => d.Label, L["Cms.TenantNew.Name"] },
        { d => d.Text, _tenant!.Name },
        { d => d.MaxLength, TenantManagement.NameMaxLength },
        { d => d.Save, name => Management.RenameAsync(Id, name, CancellationToken.None) },
    });

    private Task ChangeSlugAsync() => AskAsync(L["Cms.Tenant.ChangeSlug"], new()
    {
        { d => d.Question, L["Cms.Tenant.ChangeSlugHelp"] },
        { d => d.ConfirmText, L["Cms.Tenant.ChangeSlug"] },
        { d => d.Label, L["Cms.TenantNew.Slug"] },
        { d => d.Help, L["Cms.TenantNew.SlugHelp", Platform.Value.PlatformDomain] },
        { d => d.Text, _tenant!.Slug },
        { d => d.Direction, "ltr" },
        { d => d.MaxLength, TenantManagement.SlugMaxLength },
        { d => d.Save, slug => Management.ChangeSlugAsync(Id, slug, CancellationToken.None) },
    });

    private Task AddDomainAsync() => AskAsync(L["Cms.Tenant.AddDomain"], new()
    {
        { d => d.Question, L["Cms.Tenant.AddDomainHelp", Platform.Value.PlatformDomain] },
        { d => d.ConfirmText, L["Cms.Tenant.MakePrimary"] },
        { d => d.Label, L["Cms.Tenant.DomainName"] },
        { d => d.Direction, "ltr" },
        { d => d.MaxLength, TenantManagement.HostMaxLength },
        { d => d.Save, host => Management.SetPrimaryDomainAsync(Id, host, CancellationToken.None) },
    });

    private Task MakePrimaryAsync(string hostname) => RunAsync(async () =>
    {
        var title = L["Cms.Tenant.MakePrimary"];
        return await ConfirmDialog.AskAsync(Dialogs, title, L["Cms.Tenant.MakePrimaryQuestion", hostname], title)
            && Tell(await Management.SetPrimaryDomainAsync(Id, hostname, CancellationToken.None));
    });

    private async Task ResetPasswordAsync(OwnerContact owner)
    {
        string? password = null;
        await RunAsync(async () =>
        {
            var title = L["Cms.Users.Reset"];
            if (!await ConfirmDialog.AskAsync(Dialogs, title, L["Cms.Tenant.ResetQuestion", owner.Name], title, isDangerous: true))
            {
                return false;
            }

            var result = await OwnerPasswords.ResetAsync(Id, owner.Id, CancellationToken.None);
            password = result.IsSuccess ? result.Value : null;
            return Tell(result);
        });
        await ShowPasswordAsync(owner, password);
    }

    private async Task ChangeMobileAsync(OwnerContact owner)
    {
        string? password = null;
        await AskAsync(L["Cms.Tenant.ChangeMobile"], new()
        {
            { d => d.Question, L["Cms.Tenant.ChangeMobileHelp", owner.Name] },
            { d => d.ConfirmText, L["Cms.Tenant.ChangeMobile"] },
            { d => d.Label, L["Cms.TenantNew.OwnerMobile"] },
            { d => d.Direction, "ltr" },
            { d => d.MaxLength, LoginService.MobileInputMaxLength },
            {
                d => d.Save, async mobile =>
                {
                    var result = await OwnerMobiles.ChangeAsync(Id, owner.Id, mobile, CancellationToken.None);
                    password = result.IsSuccess ? result.Value : null;
                    return result;
                }
            },
        });

        // As it is stored now, whatever was typed.
        await ShowPasswordAsync(_owners.FirstOrDefault(o => o.Id == owner.Id), password);
    }

    private Task FreeMobileAsync(OwnerContact owner) => RunAsync(async () =>
    {
        var title = L["Cms.Tenant.FreeMobile"];
        return await ConfirmDialog.AskAsync(Dialogs, title, L["Cms.Tenant.FreeMobileQuestion", owner.Name], title, isDangerous: true)
            && Tell(await OwnerMobiles.FreeAsync(Id, owner.Id, CancellationToken.None));
    });

    private async Task ShowPasswordAsync(OwnerContact? owner, string? password)
    {
        if (owner?.Mobile is { } mobile && password is not null)
        {
            await Dialogs.ShowAsync<OneTimePasswordDialog>(
                L["Cms.Users.ResetDone", owner.Name],
                new DialogParameters<OneTimePasswordDialog> { { d => d.Mobile, mobile }, { d => d.Password, password } },
                OneTimePasswordDialog.Options);
        }
    }

    private Task SuspendAsync() => AskReasonAsync(
        L["Cms.Tenant.Suspend"],
        L["Cms.Tenant.SuspendQuestion", _tenant!.Name],
        reason => Management.SuspendAsync(Id, reason, CancellationToken.None),
        isDangerous: true);

    private Task ArchiveAsync() => AskReasonAsync(
        L["Cms.Tenant.Archive"],
        L["Cms.Tenant.ArchiveQuestion", _tenant!.Name],
        reason => Management.ArchiveAsync(Id, reason, CancellationToken.None),
        isDangerous: true);

    private Task ReactivateAsync() => AskReasonAsync(
        L["Cms.Tenant.Reactivate"],
        L["Cms.Tenant.ReactivateQuestion", _tenant!.Name],
        reason => Management.ReactivateAsync(Id, reason, CancellationToken.None));

    private Task AskReasonAsync(string title, string question, Func<string?, Task<Result>> save, bool isDangerous = false) =>
        AskAsync(title, new()
        {
            { d => d.Question, question },
            { d => d.ConfirmText, title },
            { d => d.Label, L["Cms.Tenant.Reason"] },
            { d => d.Help, L["Cms.Tenant.ReasonHelp"] },
            { d => d.Lines, 2 },
            { d => d.MaxLength, TenantManagement.ReasonMaxLength },
            { d => d.IsDangerous, isDangerous },
            { d => d.Save, save },
        });

    private Task AskAsync(string title, DialogParameters<TenantTextDialog> parameters) => RunAsync(async () =>
    {
        var dialog = await Dialogs.ShowAsync<TenantTextDialog>(title, parameters, ActionDialog.Options);
        return await dialog.Result is { Canceled: false };
    });

    /// <returns>Whether it was done; if not, says why.</returns>
    private bool Tell(Result result)
    {
        if (!result.IsSuccess)
        {
            Snackbar.Add(L[result.Error!.MessageKey].Value, Severity.Error);
        }

        return result.IsSuccess;
    }

    /// <param name="action">Whether it was done.</param>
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
                Snackbar.Add(L["Cms.Tenant.Changed"].Value, Severity.Success);
            }

            // Also when it was refused: somebody else may have changed the state meanwhile.
            await LoadAsync();
        }
        finally
        {
            _busy = false;
        }
    }
}
