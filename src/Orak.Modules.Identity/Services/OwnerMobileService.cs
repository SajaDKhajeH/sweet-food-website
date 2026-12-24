using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Orak.Modules.Identity.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Identity.Services;

/// <summary>
/// Corrects the number an owner signs in with, or frees it once the site is given up (F-PLT-16). For the SuperAdmin only,
/// and only for an owner of the tenant they look at: a number is the way into an account.
/// </summary>
public sealed class OwnerMobileService(
    OrakDbContext db,
    UserManager<ApplicationUser> users,
    ITenantDirectory tenants,
    ITenantContext tenantContext,
    IPermissionGuard guard,
    IAuditService audit,
    ILogger<OwnerMobileService> logger)
{
    /// <summary>
    /// The old number and password no longer open the account, open sessions end at their next check, and a code sent to
    /// the old number is worthless (SECURITY.md §2). Also gives a number to an owner whose own was freed.
    /// </summary>
    /// <param name="tenantId">Of the tenant the SuperAdmin looks at.</param>
    /// <param name="ownerId">The account of its owner.</param>
    /// <param name="mobile">Any accepted spelling of the number.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The temporary password, which is stored nowhere: it can only be passed on now.</returns>
    public async Task<Result<string>> ChangeAsync(Guid tenantId, Guid ownerId, string? mobile, CancellationToken ct)
    {
        var found = await FindOwnerAsync(tenantId, ownerId, ct);
        if (!found.IsSuccess)
        {
            return Result.Failure<string>(found.Error!);
        }

        if (!MobileNumber.TryNormalize(mobile, out var userName))
        {
            return Result.Failure<string>(IdentityErrors.MobileInvalid);
        }

        var owner = found.Value;
        if (owner.UserName == userName)
        {
            return Result.Failure<string>(IdentityErrors.MobileSame);
        }

        var password = TemporaryPassword.Create();
        owner.SetActive(true);
        owner.RequirePasswordChange();
        var saved = await SaveAsync(
            owner,
            userName,
            new AuditEntry("User.MobileChanged", nameof(ApplicationUser), ownerId),
            () => PasswordReplacement.ReplaceAsync(users, owner, password),
            ct);
        return saved.IsSuccess ? Result.Success(password) : Result.Failure<string>(saved.Error!);
    }

    /// <summary>
    /// Lets the number be used for another site. The account stays, without a way in, so that the history still has its
    /// name; <see cref="ChangeAsync"/> opens it again.
    /// </summary>
    public async Task<Result> FreeAsync(Guid tenantId, Guid ownerId, CancellationToken ct)
    {
        var found = await FindOwnerAsync(tenantId, ownerId, ct);
        if (!found.IsSuccess)
        {
            return found;
        }

        // Otherwise a site in use would be left without anybody who can sign in.
        if (await tenants.FindAsync(tenantId, ct) is not { Status: TenantStatus.Archived })
        {
            return Result.Failure(IdentityErrors.SiteNotArchived);
        }

        var owner = found.Value;
        if (!owner.HasMobile)
        {
            return Result.Success();
        }

        owner.SetActive(false);
        return await SaveAsync(
            owner, ApplicationUser.NoMobile(), new AuditEntry("User.MobileFreed", nameof(ApplicationUser), ownerId), null, ct);
    }

    // Authorizes, so that no caller can forget it.
    private async Task<Result<ApplicationUser>> FindOwnerAsync(Guid tenantId, Guid ownerId, CancellationToken ct)
    {
        if (guard.Require(Permission.ManagePlatform) is { IsSuccess: false } denied)
        {
            return Result.Failure<ApplicationUser>(denied.Error!);
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        var user = await db.Set<ApplicationUser>().SingleOrDefaultAsync(u => u.Id == ownerId && u.TenantId == tenantId, ct);
        return user is not null && await users.IsInRoleAsync(user, Roles.TenantOwner)
            ? Result.Success(user)
            : Result.Failure<ApplicationUser>(IdentityErrors.OwnerNotFound);
    }

    // The change of the name also changes the security stamp. The entry names no number: the log is kept for long.
    private async Task<Result> SaveAsync(
        ApplicationUser owner, string userName, AuditEntry entry, Func<Task<IdentityResult>>? then, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        using var tenant = tenantContext.BeginScope(owner.TenantId!.Value);
        var result = await users.SetUserNameAsync(owner, userName);
        if (result.Succeeded && then is not null)
        {
            result = await then();
        }

        if (!result.Succeeded)
        {
            // What was rolled back must not be taken for stored by whoever uses this context next.
            db.ChangeTracker.Clear();
            return Result.Failure(IdentityErrors.From(result, IdentityErrors.ChangeConflict));
        }

        audit.Record(entry);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        logger.LogInformation("{Action} for owner {UserId}", entry.Action, owner.Id);
        return Result.Success();
    }
}
