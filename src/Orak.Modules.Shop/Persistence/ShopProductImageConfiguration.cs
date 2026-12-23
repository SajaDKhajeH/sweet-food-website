using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class ShopProductImageConfiguration : IEntityTypeConfiguration<ShopProductImage>
{
    public void Configure(EntityTypeBuilder<ShopProductImage> builder)
    {
        builder.ToTable("ShopProductImages", Schemas.Shop);
        builder.HasKey(i => i.Id);

        builder.HasOne<ShopProduct>()
            .WithMany(p => p.Images)
            .HasForeignKey(i => new { i.TenantId, i.ProductId })
            .HasPrincipalKey(p => new { p.TenantId, p.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(i => new { i.TenantId, i.ProductId, i.SortOrder });
        builder.HasIndex(i => new { i.TenantId, i.ProductId }).IsUnique().HasFilter("[IsCover] = 1")
            .IncludeProperties(i => i.MediaAssetId);
    }
}
