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
/// The editors of the owner's own tenant (F-IDN-07). Accounts are outside the tenant query filter, so every query here
/// names the tenant. An owner is listed but never changed, so a tenant cannot lose its last one.
/// </summary>
public sealed class TenantUserService(
    OrakDbContext db,
    UserManager<ApplicationUser> users,
    ITenantContext tenantContext,
    IPlanLimits limits,
    IPermissionGuard guard,
    IAuditService audit,
    ILogger<TenantUserService> logger)
{
    public const int NameMaxLength = ApplicationUser.DisplayNameMaxLength;

    private const string LimitKey = "maxUsers";

    // Without a tenant the queries would match the accounts that have none: those of SuperAdmins.
    private Guid TenantId => tenantContext.TenantId ?? throw new TenantIsolationException("Users of a tenant need a tenant.");

    /// <returns>Owners first, then the active editors, then the inactive ones.</returns>
    public async Task<Result<IReadOnlyList<TenantUserItem>>> ListAsync(CancellationToken ct)
    {
        if (guard.Require(Permission.ManageTenantUsers) is { IsSuccess: false } denied)
        {
            return Result.Failure<IReadOnlyList<TenantUserItem>>(denied.Error!);
        }

        var tenantId = TenantId;
        return Result.Success<IReadOnlyList<TenantUserItem>>(await (
            from user in db.Set<ApplicationUser>().AsNoTracking()
            join membership in db.Set<IdentityUserRole<Guid>>() on user.Id equals membership.UserId
            join role in db.Set<ApplicationRole>() on membership.RoleId equals role.Id
            where user.TenantId == tenantId
            orderby role.Name == Roles.TenantOwner descending, user.IsActive descending, user.CreatedAt, user.Id
            select new TenantUserItem(
                user.Id,
                user.DisplayName,
                user.UserName!,
                role.Name == Roles.TenantOwner,
                user.IsActive,
                user.MustChangePassword,
                user.LastLoginAt))
            .ToListAsync(ct));
    }

    /// <param name="name">As typed.</param>
    /// <param name="mobile">Any accepted spelling of the number.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The temporary password, which is stored nowhere: it can only be passed on now.</returns>
    public async Task<Result<string>> CreateEditorAsync(string? name, string? mobile, CancellationToken ct)
    {
        if (guard.Require(Permission.ManageTenantUsers) is { IsSuccess: false } denied)
        {
            return Result.Failure<string>(denied.Error!);
        }

        var displayName = DisplayName.Validate(name);
        if (!displayName.IsSuccess)
        {
            return Result.Failure<string>(displayName.Error!);
        }

        if (!MobileNumber.TryNormalize(mobile, out var userName))
        {
            return Result.Failure<string>(IdentityErrors.MobileInvalid);
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await HasRoomAsync(ct))
        {
            return Result.Failure<string>(IdentityErrors.UserLimitReached);
        }

        var password = TemporaryPassword.Create();
        var user = ApplicationUser.CreateForTenant(TenantId, userName, displayName.Value);
        var result = await users.CreateAsync(user, password);
        if (result.Succeeded)
        {
            result = await users.AddToRoleAsync(user, Roles.TenantEditor);
        }

        if (!result.Succeeded)
        {
            return Result.Failure<string>(IdentityErrors.From(result, IdentityErrors.CreateFailed));
        }

        audit.Record(new AuditEntry(
            "User.Created",
            nameof(ApplicationUser),
            user.Id,
            new Dictionary<string, string> { ["role"] = Roles.TenantEditor }));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        logger.LogInformation("Editor {UserId} created", user.Id);
        return Result.Success(password);
    }

    /// <summary>They can no longer sign in, and open sessions end at their next check (SECURITY.md §2).</summary>
    public async Task<Result> DeactivateAsync(Guid id, CancellationToken ct)
    {
        var found = await FindEditorAsync(id, ct);
        if (!found.IsSuccess || !found.Value.IsActive)
        {
            return found;
        }

        return await SaveStateAsync(
            found.Value, isActive: false, new AuditEntry("User.Deactivated", nameof(ApplicationUser), id), ct);
    }

    /// <summary>Undoes <see cref="DeactivateAsync"/>; the password is the one they had.</summary>
    public async Task<Result> ActivateAsync(Guid id, CancellationToken ct)
    {
        var found = await FindEditorAsync(id, ct);
        if (!found.IsSuccess || found.Value.IsActive)
        {
            return found;
        }

        return await SaveStateAsync(
            found.Value, isActive: true, new AuditEntry("User.Activated", nameof(ApplicationUser), id), ct);
    }

    /// <summary>Also ends a lockout and the open sessions.</summary>
    /// <returns>The temporary password, which is stored nowhere: it can only be passed on now.</returns>
    public async Task<Result<string>> ResetPasswordAsync(Guid id, CancellationToken ct)
    {
        var found = await FindEditorAsync(id, ct);
        if (!found.IsSuccess)
        {
            return Result.Failure<string>(found.Error!);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var password = TemporaryPassword.Create();
        found.Value.RequirePasswordChange();
        var result = await PasswordReplacement.ReplaceAsync(users, found.Value, password);
        if (!result.Succeeded)
        {
            return Result.Failure<string>(IdentityErrors.From(result, IdentityErrors.ChangeConflict));
        }

        audit.Record(new AuditEntry("User.PasswordReset", nameof(ApplicationUser), id));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        logger.LogInformation("Password of editor {UserId} reset", id);
        return Result.Success(password);
    }

    // Authorizes, so that no caller can forget it.
    private async Task<Result<ApplicationUser>> FindEditorAsync(Guid id, CancellationToken ct)
    {
        if (guard.Require(Permission.ManageTenantUsers) is { IsSuccess: false } denied)
        {
            return Result.Failure<ApplicationUser>(denied.Error!);
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        var tenantId = TenantId;
        var user = await db.Set<ApplicationUser>().SingleOrDefaultAsync(u => u.Id == id && u.TenantId == tenantId, ct);
        if (user is null)
        {
            return Result.Failure<ApplicationUser>(IdentityErrors.StaffNotFound);
        }

        return await users.IsInRoleAsync(user, Roles.TenantEditor)
            ? Result.Success(user)
            : Result.Failure<ApplicationUser>(IdentityErrors.OwnerProtected);
    }

    private async Task<Result> SaveStateAsync(ApplicationUser user, bool isActive, AuditEntry entry, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (isActive && !await HasRoomAsync(ct))
        {
            return Result.Failure(IdentityErrors.UserLimitReached);
        }

        // The stamp saves the whole account.
        user.SetActive(isActive);
        var result = await users.UpdateSecurityStampAsync(user);
        if (!result.Succeeded)
        {
            return Result.Failure(IdentityErrors.From(result, IdentityErrors.ChangeConflict));
        }

        audit.Record(entry);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        logger.LogInformation("{Action} for user {UserId}", entry.Action, user.Id);
        return Result.Success();
    }

    // Changes nothing but locks the accounts of the tenant until the transaction ends: two that are added at the same
    // moment are counted one after the other. There is always a row to lock, the owner's.
    private async Task<bool> HasRoomAsync(CancellationToken ct)
    {
        var tenantId = TenantId;
        var accounts = db.Set<ApplicationUser>().Where(u => u.TenantId == tenantId);
        await accounts.ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, u => u.IsActive), ct);
        return await accounts.CountAsync(u => u.IsActive, ct) < await limits.GetAsync(LimitKey, ct);
    }
}
