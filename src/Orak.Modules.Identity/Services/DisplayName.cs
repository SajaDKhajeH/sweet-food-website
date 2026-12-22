using Orak.Modules.Identity.Domain;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Identity.Services;

internal static class DisplayName
{
    /// <returns>The normalized name.</returns>
    public static Result<string> Validate(string? name)
    {
        var normalized = PersianText.Normalize(name ?? string.Empty);
        return normalized.Length switch
        {
            0 => Result.Failure<string>(IdentityErrors.NameRequired),
            > ApplicationUser.DisplayNameMaxLength => Result.Failure<string>(IdentityErrors.NameTooLong),
            _ => Result.Success(normalized),
        };
    }
}
