using Microsoft.AspNetCore.Components.Forms;
using Orak.Modules.Content.Services;
using Orak.SharedKernel.Results;

namespace Orak.Web.Cms.Components.Pages;

public sealed partial class Settings : IDisposable
{
    private readonly CancellationTokenSource _closed = new();

    private SiteSettingsInput? _input;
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
            Show(result.Value);
        }
        else
        {
            _loadError = L[result.Error!.MessageKey];
        }
    }

    // Stored at once; the site shows it when the form is saved.
    private async Task UploadLogoAsync(IBrowserFile? file)
    {
        if (file is null || _uploading)
        {
            return;
        }

        _uploading = true;
        _wrongField = _fieldError = null;
        try
        {
            // The service enforces the size, whatever the browser claims.
            await using var content = file.OpenReadStream(long.MaxValue, _closed.Token);
            var result = await MediaService.UploadAsync(file.Name, content, _closed.Token);
            if (result.IsSuccess)
            {
                _input!.LogoMediaId = result.Value;
            }
            else
            {
                (_wrongField, _fieldError) = (nameof(_input.LogoMediaId), L[result.Error!.MessageKey]);
            }
        }
        catch (OperationCanceledException) when (_closed.IsCancellationRequested)
        {
            // The page was closed.
        }
        finally
        {
            _uploading = false;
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
                Show(result.Value);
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
        _wrongField = error.Details?.GetValueOrDefault(SiteSettingsService.ErrorField);
        _fieldError = message;
        Snackbar.Add(message, MudBlazor.Severity.Error);

        // The page is long, and the message does not say which field it means.
        if (_wrongField is not null)
        {
            await ScrollManager.ScrollIntoViewAsync($"[data-field={_wrongField}]", MudBlazor.ScrollBehavior.Smooth);
        }
    }

    // A colour input cannot be empty, so it shows the theme's colour; the service does not store that one.
    private void Show(SiteSettingsInput settings)
    {
        settings.PrimaryColor ??= SiteSettingsService.DefaultPrimaryColor;
        _input = settings;
    }

    private void ResetColor() => _input!.PrimaryColor = SiteSettingsService.DefaultPrimaryColor;

    private bool IsWrong(string field) => _wrongField == field;
}
