using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Media.Domain;
using Orak.Persistence;

namespace Orak.Modules.Media.Persistence;

internal sealed class MediaUsageConfiguration : IEntityTypeConfiguration<MediaUsage>
{
    public void Configure(EntityTypeBuilder<MediaUsage> builder)
    {
        builder.ToTable("MediaUsages", Schemas.Media);
        builder.HasKey(u => u.Id);

        builder.Property(u => u.OwnerType).HasMaxLength(MediaUsage.OwnerTypeMaxLength).IsRequired();

        builder.HasOne<MediaAsset>()
            .WithMany()
            .HasForeignKey(u => new { u.TenantId, u.MediaAssetId })
            .HasPrincipalKey(a => new { a.TenantId, a.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(u => new { u.TenantId, u.MediaAssetId, u.OwnerType, u.OwnerId }).IsUnique();
        builder.HasIndex(u => new { u.TenantId, u.OwnerType, u.OwnerId });
    }
}
