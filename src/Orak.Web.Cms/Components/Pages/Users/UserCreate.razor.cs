using MudBlazor;
using Orak.SharedKernel.Text;

namespace Orak.Web.Cms.Components.Pages.Users;

public sealed partial class UserCreate
{
    private readonly Input _input = new();
    private string? _password;
    private string _mobile = string.Empty;
    private string? _fieldError;
    private Wrong _wrong;
    private bool _busy;

    private enum Wrong
    {
        Nothing,
        Name,
        Mobile,
    }

    private async Task SaveAsync()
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
            var result = await UserService.CreateEditorAsync(_input.Name, _input.Mobile, CancellationToken.None);
            if (result.IsSuccess)
            {
                _mobile = MobileNumber.TryNormalize(_input.Mobile, out var mobile) ? mobile : string.Empty;
                _password = result.Value;
                return;
            }

            _fieldError = L[result.Error!.MessageKey];
            _wrong = result.Error.Code switch
            {
                "identity.user.name_required" or "identity.user.name_too_long" => Wrong.Name,
                "identity.user.mobile_invalid" or "identity.user.mobile_taken" => Wrong.Mobile,
                _ => Wrong.Nothing,
            };
            Snackbar.Add(_fieldError, Severity.Error);
        }
        finally
        {
            _busy = false;
        }
    }

    private sealed class Input
    {
        public string? Name { get; set; }

        public string? Mobile { get; set; }
    }
}
