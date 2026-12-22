using Orak.Modules.Shop.Services;
using Orak.SharedKernel.Results;

namespace Orak.Web.Cms.Components.Pages.Shop;

public sealed partial class ShopSettings : IDisposable
{
    private readonly CancellationTokenSource _closed = new();

    private ShopSettingsInput? _input;
    private string? _loadError;
    private string? _wrongField;
    private string? _fieldError;
    private bool _saving;
    private bool _uploading;

    public void Dispose()
    {
        _closed.Cancel();
        _closed.Dispose();
    }

    protected override async Task OnInitializedAsync()
    {
        var result = await SettingsService.GetAsync(_closed.Token);
        if (result.IsSuccess)
        {
            _input = result.Value;
        }
        else
        {
            _loadError = L[result.Error!.MessageKey];
        }
    }

    private async Task SaveAsync()
    {
        if (_saving)
        {
            return;
        }

        _saving = true;
        _wrongField = _fieldError = null;
        try
        {
            // Finished even if the page is closed meanwhile: the owner has pressed the button.
            var result = await SettingsService.SaveAsync(_input!, CancellationToken.None);
            if (result.IsSuccess)
            {
                _input = result.Value;
                Snackbar.Add(L["Cms.Settings.Saved"].Value, MudBlazor.Severity.Success);
            }
            else
            {
                await ShowErrorAsync(result.Error!);
            }
        }
        finally
        {
            _saving = false;
        }
    }

    private async Task ShowErrorAsync(Error error)
    {
        var message = L[error.MessageKey].Value;
        _wrongField = error.Details?.GetValueOrDefault(ShopSettingsService.ErrorField);
        _fieldError = message;
        Snackbar.Add(message, MudBlazor.Severity.Error);

        // The page is long, and the message does not say which field it means.
        if (_wrongField is not null)
        {
            await ScrollManager.ScrollIntoViewAsync($"[data-field={_wrongField}]", MudBlazor.ScrollBehavior.Smooth);
        }
    }

    private bool IsWrong(string field) => _wrongField == field;
}
