using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Orak.Modules.Identity.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Identity.Services;

/// <summary>
/// Gives a tenant owner a new temporary password. For the operator CLI only (F-PLT-09): it performs no authorization.
/// </summary>
public sealed class OwnerPasswordReset(
    OrakDbContext db,
    UserManager<ApplicationUser> users,
    ITenantContext tenantContext,
    IAuditService audit,
    ILogger<OwnerPasswordReset> logger)
{
    /// <returns>The temporary password. Sessions that are open end at their next check (SECURITY.md §2).</returns>
    public async Task<Result<string>> ResetAsync(string mobile, CancellationToken ct)
    {
        if (!MobileNumber.TryNormalize(mobile, out var userName))
        {
            return Result.Failure<string>(IdentityErrors.MobileInvalid);
        }

        var user = await users.FindByNameAsync(userName);
        if (user?.TenantId is not { } tenantId || !await users.IsInRoleAsync(user, Roles.TenantOwner))
        {
            return Result.Failure<string>(IdentityErrors.OwnerNotFound);
        }

        using var tenant = tenantContext.BeginScope(tenantId);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Each of these saves the user; the password also changes the security stamp.
        var password = TemporaryPassword.Create();
        user.RequirePasswordChange();
        Ensure(await users.RemovePasswordAsync(user));
        Ensure(await users.AddPasswordAsync(user, password));
        Ensure(await users.SetLockoutEndDateAsync(user, null));
        Ensure(await users.ResetAccessFailedCountAsync(user));

        audit.Record(new AuditEntry("User.PasswordReset", nameof(ApplicationUser), user.Id));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        logger.LogInformation("Password of owner {UserId} reset", user.Id);
        return Result.Success(password);
    }

    // Nothing here depends on what the operator typed, so a refusal is a fault, not an answer.
    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"The password could not be reset: {string.Join(", ", result.Errors.Select(e => e.Code))}.");
        }
    }
}
