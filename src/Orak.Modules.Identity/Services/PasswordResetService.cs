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
/// A forgotten password is replaced with a code sent by SMS (F-IDN-09, SECURITY.md §2). Open to anyone, so no answer
/// tells whether a number has an account.
/// </summary>
public sealed class PasswordResetService(
    OrakDbContext db,
    UserManager<ApplicationUser> users,
    PasswordResetFlows flows,
    PasswordResetSender sender,
    ITenantContext tenantContext,
    ITenantDirectory tenants,
    IClientIpHashProvider clientIp,
    IAuditService audit,
    TimeProvider timeProvider,
    ILogger<PasswordResetService> logger)
{
    /// <summary>Room for spaces around and between the digits.</summary>
    public const int CodeInputMaxLength = 16;

    /// <summary>The error code of a reset that has to be started again.</summary>
    public static string OverCode => IdentityErrors.ResetOver.Code;

    public const int PasswordInputMaxLength = IdentityModuleRegistration.PasswordMaxLength;

    /// <summary>Sends a code if the number has an account that may sign in; the answer is the same if not.</summary>
    /// <param name="mobile">Any accepted spelling of the number.</param>
    /// <returns>A secret that stands for this reset in the next steps.</returns>
    public Result<string> Start(string? mobile)
    {
        if (mobile is null || mobile.Length > LoginService.MobileInputMaxLength || !MobileNumber.TryNormalize(mobile, out var userName))
        {
            return Result.Failure<string>(IdentityErrors.MobileInvalid);
        }

        if (!TryCount(userName))
        {
            return Result.Failure<string>(IdentityErrors.ResetTooOften);
        }

        var (flow, code) = flows.Open(userName);
        sender.Send(flow, code);
        return Result.Success(flow.Id);
    }

    /// <summary>Another code for the same number; the earlier one no longer works.</summary>
    public Result Resend(string? id)
    {
        if (flows.Find(id) is not { } flow)
        {
            return Result.Failure(IdentityErrors.ResetOver);
        }

        if (!TryCount(flow.Mobile))
        {
            return Result.Failure(IdentityErrors.ResetTooOften);
        }

        sender.Send(flow, flow.NewCode(timeProvider.GetUtcNow()));
        return Result.Success();
    }

    /// <returns>Zero once the code, or the whole reset, is over.</returns>
    public TimeSpan CodeTimeLeft(string? id) => flows.Find(id)?.CodeTimeLeft(timeProvider.GetUtcNow()) ?? TimeSpan.Zero;

    /// <summary>After a right code <see cref="SetPasswordAsync"/> works for ten minutes.</summary>
    /// <param name="id">Of the reset.</param>
    /// <param name="code">As typed, Persian digits and spaces included.</param>
    public Result EnterCode(string? id, string? code)
    {
        if (flows.Find(id) is not { } flow)
        {
            return Result.Failure(IdentityErrors.ResetOver);
        }

        var digits = code is null || code.Length > CodeInputMaxLength
            ? string.Empty
            : string.Concat(PersianText.ToAsciiDigits(code).Where(c => !char.IsWhiteSpace(c)));
        if (flow.TryPass(digits, timeProvider.GetUtcNow()))
        {
            return Result.Success();
        }

        logger.LogWarning("Password reset code refused");
        return Result.Failure(IdentityErrors.ResetCodeInvalid);
    }

    /// <summary>
    /// Also ends a lockout, a temporary password and, through the security stamp, every open session. Nobody is signed
    /// in by it.
    /// </summary>
    /// <param name="id">Of a reset whose code was entered.</param>
    /// <param name="newPassword">Exactly as typed, which is how it is hashed.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result> SetPasswordAsync(string? id, string newPassword, CancellationToken ct)
    {
        // Refused before any hashing (SECURITY.md §4).
        if (newPassword.Length > PasswordInputMaxLength)
        {
            return Result.Failure(IdentityErrors.PasswordTooLong);
        }

        if (flows.Find(id) is not { } flow || flow.Passed() is not { } account)
        {
            return Result.Failure(IdentityErrors.ResetOver);
        }

        // A password that was changed since the code was sent, also by this very form, wins over the code.
        var user = await users.FindByIdAsync(account.UserId.ToString());
        if (user is not { IsActive: true }
            || !string.Equals(user.SecurityStamp, account.SecurityStamp, StringComparison.Ordinal)
            || !await AccountTenant.IsOpenAsync(user, tenants, ct))
        {
            flows.Close(flow);
            return Result.Failure(IdentityErrors.ResetOver);
        }

        // Nobody is signed in, so the audit entry gets its tenant from here.
        using var tenant = user.TenantId is { } tenantId ? tenantContext.BeginScope(tenantId) : null;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        user.CompletePasswordChange();
        var result = await PasswordReplacement.ReplaceAsync(users, user, newPassword);
        if (!result.Succeeded)
        {
            // The form stays usable: another password may pass.
            return Result.Failure(IdentityErrors.From(result, IdentityErrors.PasswordChangeFailed));
        }

        audit.Record(new AuditEntry("User.PasswordRecovered", nameof(ApplicationUser), user.Id));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        flows.Close(flow);

        logger.LogInformation("Password of user {UserId} reset by SMS code", user.Id);
        return Result.Success();
    }

    private bool TryCount(string mobile)
    {
        if (flows.TryCountSend(mobile, clientIp.GetIpHash()))
        {
            return true;
        }

        logger.LogWarning("Password reset code refused: too many requests");
        return false;
    }
}
