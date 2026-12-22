using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;

namespace Orak.Modules.Platform.Persistence;

internal sealed class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.ToTable("Tenants", Schemas.Platform, table =>
        {
            table.HasCheckConstraint("CK_Tenants_Vertical", "[Vertical] IN (1, 2, 3)");
            table.HasCheckConstraint("CK_Tenants_Status", "[Status] IN (1, 2, 3, 4)");
        });
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Name).HasMaxLength(Tenant.NameMaxLength).IsRequired();
        builder.Property(t => t.Slug).HasMaxLength(TenantSlug.MaxLength).IsRequired();
        builder.Property(t => t.SuspendedReason).HasMaxLength(Tenant.SuspendedReasonMaxLength);

        // ADR-0006: a tenant never changes its vertical.
        builder.Property(t => t.Vertical).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);

        builder.HasIndex(t => t.Slug).IsUnique();
    }
}
