using Microsoft.AspNetCore.Identity;
using Orak.Modules.Identity.Domain;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Identity.Services;

/// <summary>
/// The rules of SECURITY.md §2 beyond the minimum length. Input is normalized only to compare it; the password that is
/// hashed stays exactly as typed.
/// </summary>
internal sealed class PasswordPolicyValidator : IPasswordValidator<ApplicationUser>
{
    public Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user, string? password)
    {
        var error = Check(user, password ?? string.Empty);

        return Task.FromResult(error is null
            ? IdentityResult.Success
            : IdentityResult.Failed(new IdentityError { Code = error }));
    }

    private static string? Check(ApplicationUser user, string password)
    {
        // Login refuses anything longer, so such a password could be set and never used.
        if (password.Length > IdentityModuleRegistration.PasswordMaxLength)
        {
            return IdentityErrors.PasswordTooLong.Code;
        }

        if (IsMobile(password, user.UserName) || IsName(password, user.DisplayName))
        {
            return IdentityErrors.PasswordMatchesIdentity.Code;
        }

        return CommonPasswords.Contains(PersianText.ToAsciiDigits(password))
            ? IdentityErrors.PasswordTooCommon.Code
            : null;
    }

    // Any spelling of the number: +98, 0098, without the leading zero, Persian digits, separators.
    private static bool IsMobile(string password, string? userName) =>
        MobileNumber.TryNormalize(password, out var mobile) && mobile == userName;

    private static bool IsName(string password, string displayName) =>
        string.Equals(
            PersianText.Normalize(password),
            PersianText.Normalize(displayName),
            StringComparison.OrdinalIgnoreCase);
}
