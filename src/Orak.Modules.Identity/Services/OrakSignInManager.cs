using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orak.Modules.Identity.Domain;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Identity.Services;

/// <summary>
/// Decides whether an open session may go on (SECURITY.md §2). The cookie's security stamp check, the password change
/// and the Blazor circuit all ask here, so that they cannot disagree.
/// </summary>
internal sealed class OrakSignInManager(
    UserManager<ApplicationUser> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory,
    IOptions<IdentityOptions> options,
    ILogger<SignInManager<ApplicationUser>> logger,
    IAuthenticationSchemeProvider schemes,
    IUserConfirmation<ApplicationUser> confirmation,
    ITenantDirectory tenants)
    : SignInManager<ApplicationUser>(userManager, contextAccessor, claimsFactory, options, logger, schemes, confirmation)
{
    /// <returns>The session's user, or null when the session is over, also with an unchanged security stamp.</returns>
    public override async Task<ApplicationUser?> ValidateSecurityStampAsync(ClaimsPrincipal? principal)
    {
        if (principal is null)
        {
            return null;
        }

        var user = await base.ValidateSecurityStampAsync(principal);
        var reason = user is null ? "security_stamp" : await RefusalAsync(user, principal);
        if (reason is null)
        {
            return user;
        }

        Logger.LogWarning(
            "Session rejected for user {UserId}: {Reason}",
            principal.FindFirstValue(Options.ClaimsIdentity.UserIdClaimType),
            reason);
        return null;
    }

    private async Task<string?> RefusalAsync(ApplicationUser user, ClaimsPrincipal principal)
    {
        if (!user.IsActive)
        {
            return "inactive";
        }

        if (!string.Equals(
                principal.FindFirstValue(OrakClaimTypes.TenantId),
                user.TenantId?.ToString(),
                StringComparison.Ordinal))
        {
            return "tenant_mismatch";
        }

        if (user.TenantId is not { } tenantId)
        {
            return await UserManager.IsInRoleAsync(user, Roles.SuperAdmin) ? null : "no_tenant";
        }

        var tenant = await tenants.FindAsync(tenantId, CancellationToken.None);

        // PendingSetup stays: an owner signs in to set the site up before it is activated (MULTITENANCY.md §8).
        return tenant?.Status switch
        {
            TenantStatus.PendingSetup or TenantStatus.Active => null,
            null => "tenant_missing",
            _ => "tenant_status",
        };
    }
}
