using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Media.Domain;
using Orak.Persistence;

namespace Orak.Modules.Media.Persistence;

internal sealed class MediaAssetConfiguration : IEntityTypeConfiguration<MediaAsset>
{
    public void Configure(EntityTypeBuilder<MediaAsset> builder)
    {
        builder.ToTable("MediaAssets", Schemas.Media, table =>
            table.HasCheckConstraint("CK_MediaAssets_Status", "[Status] IN (1, 2)"));
        builder.HasKey(a => a.Id);
        builder.HasAlternateKey(a => new { a.TenantId, a.Id });

        builder.Property(a => a.OriginalFileName).HasMaxLength(MediaAsset.FileNameMaxLength).IsRequired();
        builder.Property(a => a.ContentType).HasMaxLength(50).IsRequired();
        builder.Property(a => a.AltText).HasMaxLength(MediaAsset.TextMaxLength).IsRequired();
        builder.Property(a => a.Title).HasMaxLength(MediaAsset.TextMaxLength);
        builder.Property(a => a.Sha256).HasMaxLength(64).IsRequired();
        builder.Property(a => a.StoragePath).HasMaxLength(MediaVariant.StoragePathMaxLength).IsRequired();

        builder.HasIndex(a => new { a.TenantId, a.IsDeleted, a.CreatedAt }).IsDescending(false, false, true)
            .IncludeProperties(a => new { a.Status, a.SizeBytes, a.IsPrivate });
        builder.HasIndex(a => new { a.TenantId, a.Sha256 });
    }
}
