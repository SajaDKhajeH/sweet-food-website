using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Orak.Modules.Identity.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Identity.Services;

/// <summary>Password sign-in to the CMS. Every attempt is audited, without the mobile or the password.</summary>
public sealed class LoginService(
    OrakDbContext db,
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signInManager,
    IAuditService audit,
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

    // A save is lost only to another write of the account, and the limit is reached after a few of those.
    private const int SaveAttempts = IdentityModuleRegistration.MaxFailedAccessAttempts + 2;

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

        var now = timeProvider.GetUtcNow();
        var entry = db.Entry(user);
        var anonymous = signInManager.Context.User;
        ClaimsPrincipal principal;

        // Repeated only for a right password, when another request wrote the account before the login was recorded.
        for (var attempt = 1; ; attempt++)
        {
            if (entry.State != EntityState.Unchanged)
            {
                await entry.ReloadAsync(ct);
            }

            if (await users.IsLockedOutAsync(user))
            {
                // Nothing is verified, but it costs the same, so that timing does not reveal the lock.
                users.PasswordHasher.HashPassword(ApplicationUser.Nobody(), password);
                return await FailAsync(user.Id, LockedOut, ct);
            }

            // Not the sign-in manager's check: it also answers "failed" for a right password when it cannot reset
            // the count, and that must not count as a failure.
            if (!await users.CheckPasswordAsync(user, password))
            {
                await CountFailureAsync(user, ct);
                return await FailAsync(user.Id, WrongPassword, ct);
            }

            if (!user.IsActive)
            {
                return await FailAsync(user.Id, Inactive, ct);
            }

            // The request is now this user's, so the audit entry and the row stamps name them as the actor.
            principal = await signInManager.CreateUserPrincipalAsync(user);
            signInManager.Context.User = principal;

            // Past the bound the account is left as it is, so that there is nothing more to lose a write to.
            if (await TryRecordSignInAsync(user, now, attempt <= SaveAttempts, ct))
            {
                break;
            }

            signInManager.Context.User = anonymous;
        }

        // Only now, so that no session is issued to an account found locked or inactive.
        var properties = new AuthenticationProperties { IsPersistent = rememberMe };
        SessionCookie.StampSignIn(properties, now);
        await signInManager.SignInAsync(user, properties);

        return Result.Success(principal.IsInRole(Roles.SuperAdmin) ? "/platform" : "/");
    }

    // The account is written only if nothing has written it since it was read, so a lock made meanwhile cannot be
    // missed. The audit entry is staged after that write and commits with it.
    private async Task<bool> TryRecordSignInAsync(
        ApplicationUser user,
        DateTimeOffset at,
        bool onAccount,
        CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (onAccount)
        {
            // A new stamp, so that a failure being counted from the old count is counted again from zero.
            if (user.AccessFailedCount != 0)
            {
                user.AccessFailedCount = 0;
                user.ConcurrencyStamp = Guid.NewGuid().ToString();
            }

            user.RecordLogin(at);

            // Written even when the time is the stored one: the write is what checks the stamp.
            db.Entry(user).Property(u => u.LastLoginAt).IsModified = true;
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                return false;
            }
        }
        else
        {
            logger.LogWarning("Last login not recorded for user {UserId}", user.Id);
        }

        audit.Record(new AuditEntry("User.LoginSucceeded", nameof(ApplicationUser), user.Id));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    // Saves at once, so it comes before the audit entry is staged. Leaves the account as stored in every case:
    // an out-of-date one would make the save of that entry fail.
    private async Task CountFailureAsync(ApplicationUser user, CancellationToken ct)
    {
        var entry = db.Entry(user);
        for (var attempt = 1; attempt <= SaveAttempts; attempt++)
        {
            // An update that lost to another request's leaves the account modified and out of date.
            if (entry.State != EntityState.Unchanged)
            {
                await entry.ReloadAsync(ct);
                if (await users.IsLockedOutAsync(user))
                {
                    return;
                }
            }

            if ((await users.AccessFailedAsync(user)).Succeeded)
            {
                if (await users.IsLockedOutAsync(user))
                {
                    logger.LogWarning("Account locked for user {UserId}", user.Id);
                }

                return;
            }
        }

        await entry.ReloadAsync(ct);
        logger.LogWarning("Failed login not counted for user {UserId}", user.Id);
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
