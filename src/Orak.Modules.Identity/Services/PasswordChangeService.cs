using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Orak.Modules.Identity.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Identity.Services;

/// <summary>Replaces a temporary password with one the user chose (SECURITY.md §2).</summary>
public sealed class PasswordChangeService(
    OrakDbContext db,
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signInManager,
    IAuditService audit,
    ILogger<PasswordChangeService> logger)
{
    /// <summary>Carried by the session of a user who has to change the password before anything else.</summary>
    public const string MustChangePasswordClaim = "orak.mustChangePassword";

    public const int PasswordInputMaxLength = IdentityModuleRegistration.PasswordMaxLength;

    /// <param name="principal">The signed-in user of this request; only their own password is changed.</param>
    /// <param name="temporaryPassword">The current password, exactly as typed.</param>
    /// <param name="newPassword">Exactly as typed, which is how it is hashed.</param>
    /// <returns>The path a user of this role starts at. The session is renewed, no longer restricted.</returns>
    public async Task<Result<string>> ChangeTemporaryPasswordAsync(
        ClaimsPrincipal principal,
        string temporaryPassword,
        string newPassword,
        CancellationToken ct)
    {
        // Refused before any hashing (SECURITY.md §4).
        if (temporaryPassword.Length > PasswordInputMaxLength)
        {
            return Result.Failure<string>(IdentityErrors.PasswordCurrentWrong);
        }

        if (newPassword.Length > PasswordInputMaxLength)
        {
            return Result.Failure<string>(IdentityErrors.PasswordTooLong);
        }

        // A session older than the last password change must not change it again, whatever it knows.
        var user = await signInManager.ValidateSecurityStampAsync(principal);
        if (user is not { IsActive: true, MustChangePassword: true })
        {
            return Result.Failure<string>(IdentityErrors.PasswordChangeRefused);
        }

        // A locked account is answered like a wrong password, and nothing is verified.
        if (await users.IsLockedOutAsync(user))
        {
            return Result.Failure<string>(IdentityErrors.PasswordCurrentWrong);
        }

        if (string.Equals(newPassword, temporaryPassword, StringComparison.Ordinal))
        {
            return Result.Failure<string>(IdentityErrors.PasswordSameAsTemporary);
        }

        var result = await TryChangeAsync(user, temporaryPassword, newPassword, ct);
        if (!result.Succeeded)
        {
            // The attempt left the account changed in memory only.
            await db.Entry(user).ReloadAsync(ct);

            var error = IdentityErrors.From(result, IdentityErrors.PasswordChangeFailed);
            if (error == IdentityErrors.PasswordCurrentWrong)
            {
                logger.LogWarning("Password change refused for user {UserId}: wrong current password", user.Id);
                await FailedPasswordCounter.CountAsync(db, users, user, logger, ct);
            }

            return Result.Failure<string>(error);
        }

        // The stamp has changed: without a new cookie this session would end at the next check.
        await signInManager.RefreshSignInAsync(user);
        logger.LogInformation("Password changed by user {UserId}", user.Id);
        return Result.Success(StartPage.For(principal));
    }

    // The password, the flag and the audit entry are written together or not at all.
    private async Task<IdentityResult> TryChangeAsync(
        ApplicationUser user,
        string temporaryPassword,
        string newPassword,
        CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Saved by the change below, which writes the whole account.
        user.CompletePasswordChange();
        var result = await users.ChangePasswordAsync(user, temporaryPassword, newPassword);
        if (!result.Succeeded)
        {
            return result;
        }

        audit.Record(new AuditEntry("User.PasswordChanged", nameof(ApplicationUser), user.Id));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return result;
    }
}
