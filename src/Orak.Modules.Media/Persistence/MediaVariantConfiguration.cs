using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Media.Domain;
using Orak.Persistence;

namespace Orak.Modules.Media.Persistence;

internal sealed class MediaVariantConfiguration : IEntityTypeConfiguration<MediaVariant>
{
    public void Configure(EntityTypeBuilder<MediaVariant> builder)
    {
        builder.ToTable("MediaVariants", Schemas.Media, table =>
            table.HasCheckConstraint("CK_MediaVariants_Format", "[Format] IN (1, 2, 3)"));
        builder.HasKey(v => v.Id);

        builder.Property(v => v.Name).HasMaxLength(MediaVariant.NameMaxLength).IsRequired();
        builder.Property(v => v.StoragePath).HasMaxLength(MediaVariant.StoragePathMaxLength).IsRequired();

        builder.HasOne<MediaAsset>()
            .WithMany(a => a.Variants)
            .HasForeignKey(v => new { v.TenantId, v.MediaAssetId })
            .HasPrincipalKey(a => new { a.TenantId, a.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(v => new { v.TenantId, v.MediaAssetId, v.Name, v.Format }).IsUnique();
    }
}
