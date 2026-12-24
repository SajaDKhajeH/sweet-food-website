using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Orak.Modules.Identity.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Identity.Services;

/// <summary>Accounts of any tenant, for the SuperAdmin only.</summary>
public sealed class PlatformUserQueries(OrakDbContext db, IPermissionGuard guard)
{
    /// <param name="tenantId">Of the tenant the SuperAdmin looks at.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<Result<IReadOnlyList<OwnerContact>>> ListOwnersAsync(Guid tenantId, CancellationToken ct)
    {
        if (guard.Require(Permission.ManagePlatform) is { IsSuccess: false } denied)
        {
            return Result.Failure<IReadOnlyList<OwnerContact>>(denied.Error!);
        }

        return Result.Success<IReadOnlyList<OwnerContact>>(await (
            from user in db.Set<ApplicationUser>().AsNoTracking()
            join membership in db.Set<IdentityUserRole<Guid>>() on user.Id equals membership.UserId
            join role in db.Set<ApplicationRole>() on membership.RoleId equals role.Id
            where user.TenantId == tenantId && role.Name == Roles.TenantOwner
            orderby user.CreatedAt, user.Id
            select new OwnerContact(user.Id, user.DisplayName, user.IsActive ? user.UserName : null, user.LastLoginAt))
            .ToListAsync(ct));
    }

    /// <returns>The display names of the accounts that exist.</returns>
    public async Task<Result<IReadOnlyDictionary<Guid, string>>> NamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (guard.Require(Permission.ManagePlatform) is { IsSuccess: false } denied)
        {
            return Result.Failure<IReadOnlyDictionary<Guid, string>>(denied.Error!);
        }

        return Result.Success<IReadOnlyDictionary<Guid, string>>(await db.Set<ApplicationUser>().AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct));
    }

    /// <param name="mobile">Any accepted spelling of the number.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The id of the account.</returns>
    public async Task<Result<Guid>> FindAsync(string? mobile, CancellationToken ct)
    {
        if (guard.Require(Permission.ManagePlatform) is { IsSuccess: false } denied)
        {
            return Result.Failure<Guid>(denied.Error!);
        }

        if (!MobileNumber.TryNormalize(mobile, out var userName))
        {
            return Result.Failure<Guid>(IdentityErrors.MobileInvalid);
        }

        var id = await db.Set<ApplicationUser>().Where(u => u.UserName == userName).Select(u => (Guid?)u.Id).SingleOrDefaultAsync(ct);
        return id is { } found ? Result.Success(found) : Result.Failure<Guid>(IdentityErrors.UserNotFound);
    }
}
