using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Orak.Modules.Identity.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Identity.Services;

/// <summary>The signed-in user's own account, whatever their role (F-IDN-08). The password: <see cref="PasswordChangeService"/>.</summary>
public sealed class AccountService(
    OrakDbContext db,
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signInManager,
    IAuditService audit)
{
    public const int NameMaxLength = ApplicationUser.DisplayNameMaxLength;

    /// <param name="principal">The signed-in user of this request.</param>
    public async Task<Result<AccountProfile>> GetAsync(ClaimsPrincipal principal) =>
        await signInManager.ValidateSecurityStampAsync(principal) is { } user
            ? Result.Success(new AccountProfile(user.DisplayName, user.UserName!))
            : Result.Failure<AccountProfile>(IdentityErrors.SessionOver);

    /// <param name="principal">The signed-in user of this request; only their own name is changed.</param>
    /// <param name="name">As typed.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result> RenameAsync(ClaimsPrincipal principal, string? name, CancellationToken ct)
    {
        var valid = DisplayName.Validate(name);
        if (!valid.IsSuccess)
        {
            return valid;
        }

        if (await signInManager.ValidateSecurityStampAsync(principal) is not { } user)
        {
            return Result.Failure(IdentityErrors.SessionOver);
        }

        if (user.DisplayName == valid.Value)
        {
            return Result.Success();
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        user.Rename(valid.Value);
        var result = await users.UpdateAsync(user);
        if (!result.Succeeded)
        {
            return Result.Failure(IdentityErrors.From(result, IdentityErrors.ChangeConflict));
        }

        // Without the names, which are personal data.
        audit.Record(new AuditEntry("User.Renamed", nameof(ApplicationUser), user.Id));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }
}
