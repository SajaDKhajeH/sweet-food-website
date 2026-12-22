using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;

namespace Orak.Modules.Platform.Persistence;

internal sealed class TenantDomainConfiguration : IEntityTypeConfiguration<TenantDomain>
{
    public void Configure(EntityTypeBuilder<TenantDomain> builder)
    {
        builder.ToTable("TenantDomains", Schemas.Platform, table =>
        {
            table.HasCheckConstraint("CK_TenantDomains_Kind", "[Kind] IN (1, 2)");
            table.HasCheckConstraint("CK_TenantDomains_Status", "[Status] IN (1, 2, 3, 4, 5, 6)");
        });
        builder.HasKey(d => d.Id);

        builder.Property(d => d.Hostname).HasMaxLength(HostName.MaxLength).IsRequired();
        builder.Property(d => d.VerificationToken).HasMaxLength(TenantDomain.VerificationTokenMaxLength);
        builder.Property(d => d.FailureReason).HasMaxLength(TenantDomain.FailureReasonMaxLength);

        builder.HasOne<Tenant>().WithMany().HasForeignKey(d => d.TenantId).OnDelete(DeleteBehavior.NoAction);

        // Global: a host leads to one tenant only.
        builder.HasIndex(d => d.Hostname).IsUnique();
        builder.HasIndex(d => d.TenantId, "IX_TenantDomains_TenantId");
        builder.HasIndex(d => d.TenantId, "IX_TenantDomains_TenantId_Primary")
            .IsUnique()
            .HasFilter("[IsPrimary] = 1 AND [Status] = 4");
        builder.HasIndex(d => new { d.Status, d.LastCheckAt });
    }
}
