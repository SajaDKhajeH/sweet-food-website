using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class SewingPhotoConfiguration : IEntityTypeConfiguration<SewingPhoto>
{
    public void Configure(EntityTypeBuilder<SewingPhoto> builder)
    {
        builder.ToTable("SewingPhotos", Schemas.Shop);
        builder.HasKey(p => p.Id);

        builder.HasOne<SewingStep>()
            .WithMany(s => s.Photos)
            .HasForeignKey(p => new { p.TenantId, p.SewingStepId })
            .HasPrincipalKey(s => new { s.TenantId, s.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(p => new { p.TenantId, p.SewingStepId, p.SortOrder });

        // A photo of one buyer never shows up in the order of another.
        builder.HasIndex(p => new { p.TenantId, p.MediaAssetId }).IsUnique();
    }
}
