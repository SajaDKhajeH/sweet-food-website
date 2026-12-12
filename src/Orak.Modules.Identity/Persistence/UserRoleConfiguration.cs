using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Identity.Domain;
using Orak.Persistence;

namespace Orak.Modules.Identity.Persistence;

internal sealed class UserRoleConfiguration : IEntityTypeConfiguration<IdentityUserRole<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserRole<Guid>> builder)
    {
        builder.ToTable("UserRoles", Schemas.Identity);
        builder.HasKey(x => new { x.UserId, x.RoleId });

        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).IsRequired();
        builder.HasOne<ApplicationRole>().WithMany().HasForeignKey(x => x.RoleId).IsRequired();
    }
}
