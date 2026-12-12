using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Identity.Domain;
using Orak.Persistence;

namespace Orak.Modules.Identity.Persistence;

internal sealed class ApplicationRoleConfiguration : IEntityTypeConfiguration<ApplicationRole>
{
    private const int NameMaxLength = 256;

    public void Configure(EntityTypeBuilder<ApplicationRole> builder)
    {
        builder.ToTable("Roles", Schemas.Identity);
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Name).HasMaxLength(NameMaxLength);
        builder.Property(r => r.NormalizedName).HasMaxLength(NameMaxLength);
        builder.Property(r => r.ConcurrencyStamp).IsConcurrencyToken();

        builder.HasIndex(r => r.NormalizedName).IsUnique().HasDatabaseName("RoleNameIndex");
    }
}
