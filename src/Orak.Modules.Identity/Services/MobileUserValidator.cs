using Microsoft.AspNetCore.Identity;
using Orak.Modules.Identity.Domain;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Identity.Services;

/// <summary>Usernames are mobile numbers in canonical form (A-06), so one number cannot have two accounts.</summary>
internal sealed class MobileUserValidator : IUserValidator<ApplicationUser>
{
    public Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user)
    {
        var isCanonical = MobileNumber.TryNormalize(user.UserName, out var mobile) && mobile == user.UserName;

        return Task.FromResult(isCanonical
            ? IdentityResult.Success
            : IdentityResult.Failed(new IdentityError { Code = IdentityErrors.MobileInvalid.Code }));
    }
}
