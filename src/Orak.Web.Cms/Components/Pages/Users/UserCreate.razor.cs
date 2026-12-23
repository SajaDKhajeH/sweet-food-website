using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Web.Cms.Components.Pages.Users;

public sealed partial class UserCreate
{
    private readonly Input _input = new();

    // Held by this page only: leaving it loses the password for good.
    private string? _password;
    private string _mobile = string.Empty;

    protected override string? FieldOf(Error error) => error.Code switch
    {
        "identity.user.name_required" or "identity.user.name_too_long" => nameof(Input.Name),
        "identity.user.mobile_invalid" or "identity.user.mobile_taken" => nameof(Input.Mobile),
        _ => null,
    };

    private Task SaveAsync() => RunAsync(async () =>
    {
        // Finished even if the page is closed meanwhile: the user has pressed the button.
        var result = await UserService.CreateEditorAsync(_input.Name, _input.Mobile, CancellationToken.None);
        if (result.IsSuccess)
        {
            _mobile = MobileNumber.TryNormalize(_input.Mobile, out var mobile) ? mobile : string.Empty;
            _password = result.Value;
        }

        return result;
    });

    private sealed class Input
    {
        public string? Name { get; set; }

        public string? Mobile { get; set; }
    }
}
