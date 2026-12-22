using Microsoft.AspNetCore.Identity;
using Orak.Modules.Identity.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Provisioning;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Tenancy;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Identity.Services;

/// <summary>For provisioning only (F-PLT-03): it performs no authorization. The roles must have been seeded.</summary>
internal sealed class TenantOwnerCreator(
    OrakDbContext db,
    UserManager<ApplicationUser> users,
    ITenantContext tenantContext,
    IAuditService audit) : ITenantOwnerCreator
{
    public async Task<Result<string>> CreateAsync(string mobile, string displayName, CancellationToken ct)
    {
        var tenantId = tenantContext.TenantId ?? throw new TenantIsolationException("An owner needs a tenant.");

        if (!MobileNumber.TryNormalize(mobile, out var userName))
        {
            return Result.Failure<string>(IdentityErrors.MobileInvalid);
        }

        var name = PersianText.Normalize(displayName);
        if (name.Length is 0 or > ApplicationUser.DisplayNameMaxLength)
        {
            return Result.Failure<string>(name.Length == 0 ? IdentityErrors.NameRequired : IdentityErrors.NameTooLong);
        }

        var password = TemporaryPassword.Create();
        var user = ApplicationUser.CreateTenantOwner(tenantId, userName, name);
        var result = await users.CreateAsync(user, password);
        if (result.Succeeded)
        {
            result = await users.AddToRoleAsync(user, Roles.TenantOwner);
        }

        if (!result.Succeeded)
        {
            return Result.Failure<string>(IdentityErrors.From(result, IdentityErrors.CreateFailed));
        }

        audit.Record(new AuditEntry(
            "User.Created",
            nameof(ApplicationUser),
            user.Id,
            new Dictionary<string, string> { ["role"] = Roles.TenantOwner }));
        await db.SaveChangesAsync(ct);
        return Result.Success(password);
    }
}
