using Orak.SharedKernel.Results;

namespace Orak.SharedKernel.Authorization;

/// <summary>
/// Authorizes the current user inside a service, which calls it before anything else (SECURITY.md §3). Implemented
/// by Identity, which other modules may not reference (ARCHITECTURE.md §3.1).
/// </summary>
public interface IPermissionGuard
{
    /// <returns>A failure to hand back to the caller unless a role of the current user has the permission.</returns>
    Result Require(Permission permission);

    /// <summary>For a part of an answer that is left out for the others. Unlike a refusal, "no" is nothing to log.</summary>
    bool IsAllowed(Permission permission);
}
