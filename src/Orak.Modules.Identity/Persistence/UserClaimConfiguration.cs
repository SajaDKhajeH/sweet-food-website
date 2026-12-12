using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Identity.Domain;
using Orak.Persistence;

namespace Orak.Modules.Identity.Persistence;

internal sealed class UserClaimConfiguration : IEntityTypeConfiguration<IdentityUserClaim<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserClaim<Guid>> builder)
    {
        builder.ToTable("UserClaims", Schemas.Identity);
        builder.HasKey(x => x.Id);

        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).IsRequired();
    }
}
