using Microsoft.AspNetCore.Identity;
using Orak.Modules.Identity.Domain;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Seeding;

namespace Orak.Modules.Identity.Services;

internal sealed class RoleSeeder(RoleManager<ApplicationRole> roles) : IDataSeeder
{
    public async Task SeedAsync(CancellationToken ct)
    {
        foreach (var name in new[] { Roles.SuperAdmin, Roles.TenantOwner, Roles.TenantEditor })
        {
            ct.ThrowIfCancellationRequested();

            if (await roles.RoleExistsAsync(name))
            {
                continue;
            }

            var result = await roles.CreateAsync(ApplicationRole.Create(name));
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Role {name} could not be created: {string.Join(", ", result.Errors.Select(e => e.Code))}.");
            }
        }
    }
}
