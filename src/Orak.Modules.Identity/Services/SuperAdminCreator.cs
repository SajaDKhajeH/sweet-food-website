using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Orak.Modules.Identity.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Identity.Services;

/// <summary>
/// Creates a SuperAdmin account. For the operator CLI only (SECURITY.md §2): it performs no authorization.
/// The roles must have been seeded.
/// </summary>
public sealed class SuperAdminCreator(
    OrakDbContext db,
    UserManager<ApplicationUser> users,
    IAuditService audit,
    ILogger<SuperAdminCreator> logger)
{
    /// <returns>The new user's id. An existing account is never changed or promoted.</returns>
    public async Task<Result<Guid>> CreateAsync(string mobile, string displayName, string password, CancellationToken ct)
    {
        if (!MobileNumber.TryNormalize(mobile, out var userName))
        {
            return Result.Failure<Guid>(IdentityErrors.MobileInvalid);
        }

        var name = PersianText.Normalize(displayName);
        if (name.Length is 0 or > ApplicationUser.DisplayNameMaxLength)
        {
            return Result.Failure<Guid>(name.Length == 0 ? IdentityErrors.NameRequired : IdentityErrors.NameTooLong);
        }

        // The account and its role are written together or not at all.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var user = ApplicationUser.CreateSuperAdmin(userName, name);
        var result = await users.CreateAsync(user, password);
        if (result.Succeeded)
        {
            result = await users.AddToRoleAsync(user, Roles.SuperAdmin);
        }

        if (!result.Succeeded)
        {
            return Result.Failure<Guid>(ToError(result));
        }

        // No name or mobile: the id is enough to find the account.
        audit.Record(new AuditEntry(
            "User.Created",
            nameof(ApplicationUser),
            user.Id,
            new Dictionary<string, string> { ["role"] = Roles.SuperAdmin }));
        await db.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);
        logger.LogInformation("SuperAdmin {UserId} created", user.Id);
        return Result.Success(user.Id);
    }

    private static Error ToError(IdentityResult result) => result.Errors.First().Code switch
    {
        nameof(IdentityErrorDescriber.DuplicateUserName) => IdentityErrors.MobileTaken,
        nameof(IdentityErrorDescriber.InvalidUserName) => IdentityErrors.MobileInvalid,
        nameof(IdentityErrorDescriber.PasswordTooShort) or
        nameof(IdentityErrorDescriber.PasswordRequiresUniqueChars) => IdentityErrors.PasswordTooShort,
        var code when code == IdentityErrors.MobileInvalid.Code => IdentityErrors.MobileInvalid,
        var code when code == IdentityErrors.PasswordTooLong.Code => IdentityErrors.PasswordTooLong,
        var code when code == IdentityErrors.PasswordTooCommon.Code => IdentityErrors.PasswordTooCommon,
        var code when code == IdentityErrors.PasswordMatchesIdentity.Code => IdentityErrors.PasswordMatchesIdentity,
        _ => IdentityErrors.CreateFailed,
    };
}
