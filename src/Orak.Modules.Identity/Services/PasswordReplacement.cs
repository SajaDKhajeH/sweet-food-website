using Microsoft.AspNetCore.Identity;
using Orak.Modules.Identity.Domain;

namespace Orak.Modules.Identity.Services;

/// <summary>Sets a password without knowing the old one.</summary>
internal static class PasswordReplacement
{
    /// <summary>
    /// Also ends a lockout and, through the security stamp, the open sessions. Each step saves the whole account, so
    /// the caller opens the transaction and gives it up when a step is refused.
    /// </summary>
    public static async Task<IdentityResult> ReplaceAsync(UserManager<ApplicationUser> users, ApplicationUser user, string password)
    {
        Func<Task<IdentityResult>>[] steps =
        [
            () => users.RemovePasswordAsync(user),
            () => users.AddPasswordAsync(user, password),
            () => users.SetLockoutEndDateAsync(user, null),
            () => users.ResetAccessFailedCountAsync(user),
        ];
        foreach (var step in steps)
        {
            var result = await step();
            if (!result.Succeeded)
            {
                return result;
            }
        }

        return IdentityResult.Success;
    }
}
