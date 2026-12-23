using Bunit;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using Orak.SharedKernel.Results;
using Orak.Web.Cms.Components.Pages.Platform;
using Orak.Web.Cms.Components.Shared;

namespace Orak.ComponentTests;

/// <summary>The dialogs that ask before something is done, and those that do it themselves.</summary>
[Trait("Feature", "F-PLT-05")]
[Trait("Feature", "F-CNT-17")]
public sealed class ActionDialogTests : IAsyncDisposable
{
    private readonly MediaTestContext _context = new();

    public ValueTask DisposeAsync() => _context.DisposeAsync();

    [Fact]
    public async Task Refused_KeepsWhatWasTypedAndSaysWhy()
    {
        var typed = new List<string?>();
        var dialog = await Open(new()
        {
            { d => d.Question, "Archive?" },
            { d => d.ConfirmText, "Archive" },
            { d => d.Label, "Reason" },
            { d => d.MaxLength, 100 },
            {
                d => d.Save, text =>
                {
                    typed.Add(text);
                    return Task.FromResult(text == "Closed"
                        ? Result.Success()
                        : Result.Failure(new Error("platform.tenant.reason_required", "Platform.Tenant.ReasonRequired")));
                }
            },
        });

        await Submit();
        _context.Dialogs.Find(".mud-input-error").ShouldNotBeNull();
        _context.Dialogs.FindAll(".mud-dialog [role=alert]").ShouldBeEmpty("the field itself says what is wrong");
        dialog.Result.IsCompleted.ShouldBeFalse();

        await _context.Dialogs.InvokeAsync(() => _context.Dialogs.Find("[data-field=Text]").Change("Closed"));
        await Submit();

        typed.ShouldBe([null, "Closed"]);
        (await dialog.Result).ShouldNotBeNull().Canceled.ShouldBeFalse();
    }

    private Task Submit() => _context.Dialogs.InvokeAsync(() => _context.Dialogs.Find(".mud-dialog form, form").Submit());

    private async Task<IDialogReference> Open(DialogParameters<TenantTextDialog> parameters)
    {
        IDialogReference dialog = null!;
        await _context.Dialogs.InvokeAsync(async () =>
            dialog = await _context.DialogService.ShowAsync<TenantTextDialog>("Archive", parameters, ActionDialog.Options));
        return dialog;
    }
}
