using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Orak.Modules.Identity.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Identity.Services;

/// <summary>Password sign-in to the CMS. Every attempt is audited, without the mobile or the password.</summary>
public sealed class LoginService(
    OrakDbContext db,
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signInManager,
    ITenantDirectory tenants,
    IAuditService audit,
    IServiceProvider services,
    TimeProvider timeProvider,
    ILogger<LoginService> logger)
{
    /// <summary>Room for any accepted spelling of a mobile number, separators included.</summary>
    public const int MobileInputMaxLength = 32;

    public const int PasswordInputMaxLength = IdentityModuleRegistration.PasswordMaxLength;

    private const string InputTooLong = "input_too_long";
    private const string UnknownAccount = "unknown_account";
    private const string WrongPassword = "wrong_password";
    private const string Inactive = "inactive";
    private const string LockedOut = "locked_out";
    private const string TenantClosed = "tenant_status";

    // Internal, so it cannot be a parameter of this public constructor.
    private readonly KnownDevices _devices = services.GetRequiredService<KnownDevices>();

    /// <param name="mobile">As typed; any accepted spelling of the number.</param>
    /// <param name="password">Exactly as typed, which is how it was hashed.</param>
    /// <returns>The path a user of this role starts at.</returns>
    public async Task<Result<string>> SignInAsync(string mobile, string password, bool rememberMe, CancellationToken ct)
    {
        // Refused before any lookup or hashing: the answer is as quick for every account, so it names none.
        if (mobile.Length > MobileInputMaxLength || password.Length > PasswordInputMaxLength)
        {
            return await FailAsync(null, InputTooLong, ct);
        }

        var user = MobileNumber.TryNormalize(mobile, out var userName) ? await users.FindByNameAsync(userName) : null;
        if (user is null)
        {
            // Costs what a password check costs, so that timing does not reveal which numbers have accounts.
            users.PasswordHasher.HashPassword(ApplicationUser.Nobody(), password);
            return await FailAsync(null, UnknownAccount, ct);
        }

        // Strangers must not be able to lock the user out for good, so a browser of the user has attempts of its own.
        var isLocked = await users.IsLockedOutAsync(user);
        if (isLocked && !_devices.MayTryLocked(signInManager.Context, user.Id))
        {
            // Nothing is verified, but it costs the same, so that timing does not reveal the lock.
            users.PasswordHasher.HashPassword(ApplicationUser.Nobody(), password);
            return await FailAsync(user.Id, LockedOut, ct);
        }

        var lockoutEnd = user.LockoutEnd;

        // Not the sign-in manager's check: it also answers "failed" for a right password when it cannot reset the
        // count, and that must not count as a failure.
        if (!await users.CheckPasswordAsync(user, password))
        {
            if (!isLocked)
            {
                await FailedPasswordCounter.CountAsync(db, users, user, logger, ct);
            }

            return await FailAsync(user.Id, WrongPassword, ct);
        }

        // A rehash that lost to another write leaves the account modified, which would fail the next save.
        var entry = db.Entry(user);
        if (entry.State != EntityState.Unchanged)
        {
            await entry.ReloadAsync(ct);
        }

        if (!user.IsActive)
        {
            return await FailAsync(user.Id, Inactive, ct);
        }

        // One that is suspended from here on ends the session at its first check.
        if (!await AccountTenant.IsOpenAsync(user, tenants, ct))
        {
            return await FailAsync(user.Id, TenantClosed, ct);
        }

        var now = timeProvider.GetUtcNow();
        var principal = await signInManager.CreateUserPrincipalAsync(user);
        if (!await TryRecordSignInAsync(user.Id, lockoutEnd, principal, now, ct))
        {
            // Changed since it was read: locked if the lock is another one now, deactivated otherwise.
            await entry.ReloadAsync(ct);
            return await FailAsync(user.Id, user.LockoutEnd != lockoutEnd ? LockedOut : Inactive, ct);
        }

        // Only now, so that no session is issued to an account found locked or inactive.
        var properties = new AuthenticationProperties { IsPersistent = rememberMe };
        SessionCookie.StampSignIn(properties, now);
        await signInManager.SignInAsync(user, properties);
        _devices.Remember(signInManager.Context, user.Id);

        return Result.Success(StartPage.For(principal));
    }

    // One statement both checks the account and writes it, so a lock or deactivation cannot slip between the two.
    // The audit entry commits with it. The tracked user is left as it was read.
    private async Task<bool> TryRecordSignInAsync(
        Guid userId,
        DateTimeOffset? lockoutEnd,
        ClaimsPrincipal principal,
        DateTimeOffset at,
        CancellationToken ct)
    {
        // New, so that a failure being counted from the old values is counted again from the new ones.
        var stamp = Guid.NewGuid().ToString();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // No interceptor sees this statement, so the row is stamped here.
        var written = await db.Set<ApplicationUser>()
            .Where(u => u.Id == userId && u.IsActive && u.LockoutEnd == lockoutEnd)
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(u => u.LastLoginAt, at)
                    .SetProperty(u => u.AccessFailedCount, 0)
                    .SetProperty(u => u.ConcurrencyStamp, stamp)
                    .SetProperty(u => u.UpdatedAt, at)
                    .SetProperty(u => u.UpdatedBy, userId),
                ct);
        if (written == 0)
        {
            return false;
        }

        // The request is now this user's, so the audit entry names them as the actor.
        signInManager.Context.User = principal;
        audit.Record(new AuditEntry("User.LoginSucceeded", nameof(ApplicationUser), userId));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    private async Task<Result<string>> FailAsync(Guid? userId, string reason, CancellationToken ct)
    {
        audit.Record(new AuditEntry(
            "User.LoginFailed",
            nameof(ApplicationUser),
            userId,
            new Dictionary<string, string> { ["reason"] = reason }));
        await db.SaveChangesAsync(ct);

        logger.LogWarning("Login failed for user {UserId}: {Reason}", userId, reason);
        return Result.Failure<string>(IdentityErrors.LoginInvalid);
    }
}
