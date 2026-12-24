using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;

namespace Orak.Modules.Studio.Persistence;

internal sealed class PortfolioImageConfiguration : IEntityTypeConfiguration<PortfolioImage>
{
    public void Configure(EntityTypeBuilder<PortfolioImage> builder)
    {
        builder.ToTable("PortfolioImages", Schemas.Studio);
        builder.HasKey(i => i.Id);

        builder.HasOne<PortfolioItem>()
            .WithMany(p => p.Images)
            .HasForeignKey(i => new { i.TenantId, i.ItemId })
            .HasPrincipalKey(p => new { p.TenantId, p.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(i => new { i.TenantId, i.ItemId, i.SortOrder }).IncludeProperties(i => i.MediaAssetId);
    }
}
