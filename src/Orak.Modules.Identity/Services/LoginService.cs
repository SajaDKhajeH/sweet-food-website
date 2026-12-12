using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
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

        var check = await signInManager.CheckPasswordSignInAsync(user, password, lockoutOnFailure: false);
        if (!check.Succeeded)
        {
            return await FailAsync(user.Id, WrongPassword, ct);
        }

        if (!user.IsActive)
        {
            return await FailAsync(user.Id, Inactive, ct);
        }

        var now = timeProvider.GetUtcNow();
        var properties = new AuthenticationProperties { IsPersistent = rememberMe };
        SessionCookie.StampSignIn(properties, now);
        await signInManager.SignInAsync(user, properties);

        // The request is now this user's, so the audit entry and the row stamps name them as the actor.
        var principal = await signInManager.CreateUserPrincipalAsync(user);
        signInManager.Context.User = principal;

        user.RecordLogin(now);
        audit.Record(new AuditEntry("User.LoginSucceeded", nameof(ApplicationUser), user.Id));
        await db.SaveChangesAsync(ct);

        return Result.Success(principal.IsInRole(Roles.SuperAdmin) ? "/platform" : "/");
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
