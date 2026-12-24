using Microsoft.AspNetCore.Identity;
using Orak.Modules.Identity.Domain;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Identity.Services;

/// <summary>Usernames are mobile numbers in canonical form (A-06), so one number cannot have two accounts. Only an account that nobody can use may have none.</summary>
internal sealed class MobileUserValidator : IUserValidator<ApplicationUser>
{
    public Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user)
    {
        var isCanonical = MobileNumber.TryNormalize(user.UserName, out var mobile) && mobile == user.UserName;
        var isFreed = !user.HasMobile && !user.IsActive;

        return Task.FromResult(isCanonical || isFreed
            ? IdentityResult.Success
            : IdentityResult.Failed(new IdentityError { Code = IdentityErrors.MobileInvalid.Code }));
    }
}
