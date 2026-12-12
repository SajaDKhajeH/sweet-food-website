using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Identity.Domain;
using Orak.Persistence;

namespace Orak.Modules.Identity.Persistence;

// OrakDbContext is not an IdentityDbContext, so these configurations restate what that base class would.
internal sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    // 09xxxxxxxxx
    private const int UserNameMaxLength = 11;
    private const int EmailMaxLength = 256;

    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.ToTable("Users", Schemas.Identity);
        builder.HasKey(u => u.Id);

        builder.Property(u => u.UserName).HasMaxLength(UserNameMaxLength).IsRequired();
        builder.Property(u => u.NormalizedUserName).HasMaxLength(UserNameMaxLength).IsRequired();
        builder.Property(u => u.Email).HasMaxLength(EmailMaxLength);
        builder.Property(u => u.NormalizedEmail).HasMaxLength(EmailMaxLength);
        builder.Property(u => u.PhoneNumber).HasMaxLength(20);
        builder.Property(u => u.DisplayName).HasMaxLength(ApplicationUser.DisplayNameMaxLength).IsRequired();
        builder.Property(u => u.ConcurrencyStamp).IsConcurrencyToken();

        // Global, not per tenant: one account per mobile (A-05).
        builder.HasIndex(u => u.NormalizedUserName).IsUnique().HasDatabaseName("UserNameIndex");
        builder.HasIndex(u => u.NormalizedEmail).HasDatabaseName("EmailIndex");

        // No foreign key: tenants belong to another module.
        builder.HasIndex(u => u.TenantId);
    }
}
