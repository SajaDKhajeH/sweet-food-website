using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Persistence;

internal sealed class ShopProductConfiguration : IEntityTypeConfiguration<ShopProduct>
{
    public void Configure(EntityTypeBuilder<ShopProduct> builder)
    {
        builder.ToTable("ShopProducts", Schemas.Shop, table =>
        {
            table.HasCheckConstraint("CK_ShopProducts_Status", "[Status] IN (1, 2, 3)");
            table.HasCheckConstraint("CK_ShopProducts_SaleUnit", "[SaleUnit] IN (1, 2)");
            table.HasCheckConstraint("CK_ShopProducts_UnitPriceRial", "[UnitPriceRial] > 0");
            table.HasCheckConstraint("CK_ShopProducts_MinQuantity", "[MinQuantity] > 0");
            table.HasCheckConstraint("CK_ShopProducts_QuantityStep", "[QuantityStep] > 0");
            table.HasCheckConstraint("CK_ShopProducts_LowStockQuantity", "[LowStockQuantity] >= 0");
            table.HasCheckConstraint("CK_ShopProducts_Fit", "[Fit] IN (1, 2, 3, 4)");
            table.HasCheckConstraint("CK_ShopProducts_Stretch", "[Stretch] IN (1, 2, 3)");
            table.HasCheckConstraint("CK_ShopProducts_Sheerness", "[Sheerness] IN (1, 2, 3)");
            table.HasCheckConstraint("CK_ShopProducts_AskedMeasures", "[AskedMeasures] BETWEEN 0 AND 255");
            table.HasCheckConstraint("CK_ShopProducts_SewingExtraRial", "[SewingExtraRial] > 0");
        });
        builder.HasKey(p => p.Id);
        builder.HasAlternateKey(p => new { p.TenantId, p.Id });

        builder.Property(p => p.Name).HasMaxLength(ShopProductInput.NameMaxLength).IsRequired();
        builder.Property(p => p.Slug).HasMaxLength(Slug.MaxLength).IsRequired();
        builder.Property(p => p.ShortDescription).HasMaxLength(ShopProductInput.TextMaxLength);
        builder.Property(p => p.UnitPriceRial).HasPrecision(18, 0);
        builder.Property(p => p.SewingExtraRial).HasPrecision(18, 0);
        builder.Property(p => p.MinQuantity).HasPrecision(9, 2);
        builder.Property(p => p.QuantityStep).HasPrecision(9, 2);
        builder.Property(p => p.LowStockQuantity).HasPrecision(9, 2);
        builder.Property(p => p.Composition).HasMaxLength(ShopProductInput.TextMaxLength);
        builder.Property(p => p.UsageText).HasMaxLength(ShopProductInput.TextMaxLength);
        builder.Property(p => p.CareText).HasMaxLength(ShopProductInput.TextMaxLength);
        builder.Property(p => p.ModelSize).HasMaxLength(SizeNames.MaxLength);
        builder.Property(p => p.SeoTitle).HasMaxLength(ShopProductInput.NameMaxLength);
        builder.Property(p => p.SeoDescription).HasMaxLength(ShopProductInput.TextMaxLength);
        builder.Property(p => p.RowVersion).IsRowVersion();

        builder.HasOne<ShopCategory>()
            .WithMany()
            .HasForeignKey(p => new { p.TenantId, p.CategoryId })
            .HasPrincipalKey(c => new { c.TenantId, c.Id })
            .OnDelete(DeleteBehavior.NoAction);

        // A chart that is in use cannot be deleted.
        builder.HasOne<SizeChart>()
            .WithMany()
            .HasForeignKey(p => new { p.TenantId, p.SizeChartId })
            .HasPrincipalKey(c => new { c.TenantId, c.Id })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(p => new { p.TenantId, p.Slug }).IsUnique();
        builder.HasIndex(p => new { p.TenantId, p.CategoryId, p.Status, p.SortOrder });

        // The lists and filters of the site look at every published product, but not at its long texts.
        builder.HasIndex(p => new { p.TenantId, p.Status, p.CreatedAt }).IsDescending(false, false, true)
            .IncludeProperties(p => new
            {
                p.CategoryId,
                p.SaleUnit,
                p.UnitPriceRial,
                p.MinQuantity,
                p.LowStockQuantity,
                p.IsFeatured,
                p.SortOrder,
                p.Name,
                p.Composition,
                p.UsageText,
            });
    }
}
