using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Orak.Modules.Identity.Domain;
using Orak.SharedKernel.Security;

namespace Orak.Modules.Identity.Services;

/// <summary>
/// Adds the account's tenant and restrictions to the session. Every principal is built here, also the one that replaces it when
/// the security stamp is revalidated, so a restriction cannot be lost on the way.
/// </summary>
internal sealed class ApplicationUserClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    RoleManager<ApplicationRole> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, ApplicationRole>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        if (user.TenantId is { } tenantId)
        {
            identity.AddClaim(new Claim(OrakClaimTypes.TenantId, tenantId.ToString()));
        }

        if (user.MustChangePassword)
        {
            identity.AddClaim(new Claim(PasswordChangeService.MustChangePasswordClaim, bool.TrueString));
        }

        return identity;
    }
}
