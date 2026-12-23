using Microsoft.EntityFrameworkCore;
using Orak.Modules.Identity.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Identity.Services;

/// <summary>
/// Helps an owner who can neither sign in nor receive a code (F-PLT-11). For the SuperAdmin only. A SuperAdmin's own
/// password is reset on the server and nowhere else.
/// </summary>
public sealed class OwnerPasswordService(OrakDbContext db, IPermissionGuard guard, OperatorPasswordReset operators)
{
    /// <param name="tenantId">Of the tenant the SuperAdmin looks at.</param>
    /// <param name="ownerId">The account of its owner.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The temporary password, which is stored nowhere: it can only be passed on now.</returns>
    public async Task<Result<string>> ResetAsync(Guid tenantId, Guid ownerId, CancellationToken ct)
    {
        if (guard.Require(Permission.ManagePlatform) is { IsSuccess: false } denied)
        {
            return Result.Failure<string>(denied.Error!);
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        var mobile = await db.Set<ApplicationUser>()
            .Where(u => u.Id == ownerId && u.TenantId == tenantId)
            .Select(u => u.UserName)
            .SingleOrDefaultAsync(ct);

        // Only an account with the role of an owner is found there.
        return mobile is null
            ? Result.Failure<string>(IdentityErrors.OwnerNotFound)
            : await operators.ResetOwnerAsync(mobile, ct);
    }
}
