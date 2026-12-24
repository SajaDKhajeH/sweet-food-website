using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Studio.Domain;
using Orak.Modules.Studio.Services;
using Orak.Persistence;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Studio.Persistence;

internal sealed class StudioRequestConfiguration : IEntityTypeConfiguration<StudioRequest>
{
    public void Configure(EntityTypeBuilder<StudioRequest> builder)
    {
        builder.ToTable("StudioRequests", Schemas.Studio, table =>
        {
            table.HasCheckConstraint("CK_StudioRequests_Kind", "[Kind] IN (1, 2)");
            table.HasCheckConstraint("CK_StudioRequests_Source", "[Source] BETWEEN 1 AND 4");
            table.HasCheckConstraint("CK_StudioRequests_Status", "[Status] BETWEEN 1 AND 6");
            table.HasCheckConstraint("CK_StudioRequests_Automation", "[Automation] BETWEEN 1 AND 4");
        });
        builder.HasKey(r => r.Id);
        builder.HasAlternateKey(r => new { r.TenantId, r.Id });

        builder.Property(r => r.ReferenceCode).HasMaxLength(ReferenceCode.MaxLength).IsRequired();
        builder.Property(r => r.FullName).HasMaxLength(StudioText.ShortMaxLength).IsRequired();
        builder.Property(r => r.Mobile).HasMaxLength(11).IsRequired();
        builder.Property(r => r.OfferingTitle).HasMaxLength(StudioText.TitleMaxLength);
        builder.Property(r => r.EventText).HasMaxLength(StudioText.ShortMaxLength);
        builder.Property(r => r.City).HasMaxLength(StudioText.ShortMaxLength);
        builder.Property(r => r.Message).HasMaxLength(StudioText.LongTextMaxLength);
        builder.Property(r => r.IpHash).HasMaxLength(64);
        builder.Property(r => r.AutomationReference).HasMaxLength(StudioText.ShortMaxLength);
        builder.Property(r => r.RowVersion).IsRowVersion();

        builder.HasOne<Offering>()
            .WithMany()
            .HasForeignKey(r => new { r.TenantId, r.OfferingId })
            .HasPrincipalKey(o => new { o.TenantId, o.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(r => new { r.TenantId, r.ReferenceCode }).IsUnique();
        builder.HasIndex(r => new { r.TenantId, r.FormId }).IsUnique();
        builder.HasIndex(r => new { r.TenantId, r.Status, r.CreatedAt }).IsDescending(false, false, true);
        builder.HasIndex(r => new { r.TenantId, r.CreatedAt });
        builder.HasIndex(r => new { r.TenantId, r.Mobile });
        builder.HasIndex(r => new { r.TenantId, r.OfferingId });
        builder.HasIndex(r => new { r.TenantId, r.FollowUpOn }).HasFilter("[FollowUpOn] IS NOT NULL");
        builder.HasIndex(r => new { r.TenantId, r.AutomationNextAt }).HasFilter("[AutomationNextAt] IS NOT NULL");
    }
}
