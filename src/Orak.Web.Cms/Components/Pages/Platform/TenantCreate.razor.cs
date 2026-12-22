using MudBlazor;
using Orak.Modules.Platform.Services;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Text;

namespace Orak.Web.Cms.Components.Pages.Platform;

public sealed partial class TenantCreate
{
    private readonly Input _input = new();

    // The slug is checked while the form is filled in, and the database context does one thing at a time.
    private readonly SemaphoreSlim _database = new(1, 1);

    // Held by this page only: leaving it loses the password for good.
    private ProvisionedTenant? _created;
    private string _ownerMobile = string.Empty;
    private string? _freeHost;
    private string? _wrongField;
    private string? _fieldError;
    private bool _busy;

    private string SlugHelp => _freeHost is null ? L["Cms.TenantNew.SlugHelp"] : L["Cms.TenantNew.SlugFree", _freeHost];

    public void Dispose() => _database.Dispose();

    private async Task CheckSlugAsync(string? slug)
    {
        _input.Slug = slug;
        _freeHost = null;
        if (_wrongField == nameof(Input.Slug))
        {
            _wrongField = _fieldError = null;
        }

        if (_busy || string.IsNullOrWhiteSpace(slug))
        {
            return;
        }

        var result = await OneAtATimeAsync(() => Management.CheckSlugAsync(slug, CancellationToken.None));

        // Typed on, or sent, while this was being asked.
        if (_busy || _input.Slug != slug)
        {
            return;
        }

        if (result.IsSuccess)
        {
            _freeHost = result.Value;
        }
        else
        {
            ShowError(result.Error!);
        }
    }

    private async Task SaveAsync()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        _wrongField = _fieldError = null;
        try
        {
            // Finished even if the page is closed meanwhile: the user has pressed the button.
            var result = await OneAtATimeAsync(() => Management.CreateAsync(
                _input.Name, _input.Slug, _input.Vertical, _input.OwnerName, _input.OwnerMobile, CancellationToken.None));
            if (result.IsSuccess)
            {
                _ownerMobile = MobileNumber.TryNormalize(_input.OwnerMobile, out var mobile) ? mobile : string.Empty;
                _created = result.Value;
            }
            else
            {
                ShowError(result.Error!);
                Snackbar.Add(_fieldError!, Severity.Error);
            }
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task<Result<T>> OneAtATimeAsync<T>(Func<Task<Result<T>>> action)
    {
        await _database.WaitAsync();
        try
        {
            return await action();
        }
        finally
        {
            _database.Release();
        }
    }

    private void ShowError(Error error)
    {
        _fieldError = L[error.MessageKey];
        _wrongField = error.Code switch
        {
            "platform.tenant.name_required" or "platform.tenant.name_too_long" => nameof(Input.Name),
            "platform.tenant.slug_invalid" or "platform.tenant.slug_reserved" or "platform.tenant.slug_taken" => nameof(Input.Slug),
            "identity.user.name_required" or "identity.user.name_too_long" => nameof(Input.OwnerName),
            "identity.user.mobile_invalid" or "identity.user.mobile_taken" => nameof(Input.OwnerMobile),
            _ => null,
        };
    }

    private bool IsWrong(string field) => _wrongField == field;

    private sealed class Input
    {
        public string? Name { get; set; }

        public string? Slug { get; set; }

        public Vertical Vertical { get; set; } = Vertical.Shop;

        public string? OwnerName { get; set; }

        public string? OwnerMobile { get; set; }
    }
}
