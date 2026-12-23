using Microsoft.Extensions.Logging;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;

namespace Orak.Modules.Identity.Services;

/// <summary>Checks the current user against the matrix in <see cref="Permissions"/>; nobody signed in has no role.</summary>
internal sealed class PermissionGuard(ICurrentUser currentUser, ILogger<PermissionGuard> logger) : IPermissionGuard
{
    public Result Require(Permission permission)
    {
        if (IsAllowed(permission))
        {
            return Result.Success();
        }

        // SECURITY.md §10.
        logger.LogWarning("Permission {Permission} refused for user {UserId}", permission, currentUser.UserId);
        return Result.Failure(IdentityErrors.AccessDenied);
    }

    public bool IsAllowed(Permission permission) => Permissions.RolesFor(permission).Any(currentUser.IsInRole);
}
