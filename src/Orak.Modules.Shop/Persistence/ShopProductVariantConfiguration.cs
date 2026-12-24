using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class ShopProductVariantConfiguration : IEntityTypeConfiguration<ShopProductVariant>
{
    public void Configure(EntityTypeBuilder<ShopProductVariant> builder)
    {
        builder.ToTable("ShopProductVariants", Schemas.Shop, table =>
            table.HasCheckConstraint("CK_ShopProductVariants_StockQuantity", "[StockQuantity] >= 0"));
        builder.HasKey(v => v.Id);

        builder.Property(v => v.ColorName).HasMaxLength(ShopProductInput.NameMaxLength);
        builder.Property(v => v.SizeName).HasMaxLength(SizeNames.MaxLength);
        builder.Property(v => v.ColorHex).HasMaxLength(7);
        builder.Property(v => v.StockQuantity).HasPrecision(9, 2);

        builder.HasOne<ShopProduct>()
            .WithMany(p => p.Variants)
            .HasForeignKey(v => new { v.TenantId, v.ProductId })
            .HasPrincipalKey(p => new { p.TenantId, p.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(v => new { v.TenantId, v.ProductId, v.SortOrder })
            .IncludeProperties(v => new { v.IsActive, v.StockQuantity, v.ColorName, v.ColorHex, v.SizeName });
    }
}
