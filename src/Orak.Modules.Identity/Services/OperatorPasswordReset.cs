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
/// Gives an owner or a SuperAdmin a new temporary password. For the operator CLI (F-PLT-09) and
/// <see cref="OwnerPasswordService"/>: it performs no authorization.
/// </summary>
public sealed class OperatorPasswordReset(
    OrakDbContext db,
    UserManager<ApplicationUser> users,
    ITenantContext tenantContext,
    IAuditService audit,
    ILogger<OperatorPasswordReset> logger)
{
    /// <returns>The temporary password. Sessions that are open end at their next check (SECURITY.md §2).</returns>
    public Task<Result<string>> ResetOwnerAsync(string mobile, CancellationToken ct) =>
        ResetAsync(mobile, Roles.TenantOwner, IdentityErrors.OwnerNotFound, ct);

    /// <summary>The only way for a SuperAdmin who forgot the password: a code by SMS is not sent to them.</summary>
    /// <returns>The temporary password.</returns>
    public Task<Result<string>> ResetSuperAdminAsync(string mobile, CancellationToken ct) =>
        ResetAsync(mobile, Roles.SuperAdmin, IdentityErrors.SuperAdminNotFound, ct);

    private async Task<Result<string>> ResetAsync(string mobile, string role, Error notFound, CancellationToken ct)
    {
        if (!MobileNumber.TryNormalize(mobile, out var userName))
        {
            return Result.Failure<string>(IdentityErrors.MobileInvalid);
        }

        var user = await users.FindByNameAsync(userName);
        if (user is null || !await users.IsInRoleAsync(user, role))
        {
            return Result.Failure<string>(notFound);
        }

        // No tenant is in charge, so the audit entry gets its tenant from here. A SuperAdmin has none.
        using var tenant = user.TenantId is { } tenantId ? tenantContext.BeginScope(tenantId) : null;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var password = TemporaryPassword.Create();
        user.RequirePasswordChange();
        Ensure(await PasswordReplacement.ReplaceAsync(users, user, password));

        audit.Record(new AuditEntry("User.PasswordReset", nameof(ApplicationUser), user.Id));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        logger.LogInformation("Password of {Role} {UserId} reset", role, user.Id);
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
