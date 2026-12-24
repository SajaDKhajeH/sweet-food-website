using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class OrderLineConfiguration : IEntityTypeConfiguration<OrderLine>
{
    public void Configure(EntityTypeBuilder<OrderLine> builder)
    {
        builder.ToTable("OrderLines", Schemas.Shop, table =>
        {
            table.HasCheckConstraint("CK_OrderLines_Quantity", "[Quantity] > 0");
            table.HasCheckConstraint("CK_OrderLines_SaleUnit", "[SaleUnit] IN (1, 2)");
            table.HasCheckConstraint("CK_OrderLines_ListPriceRial", "[ListPriceRial] >= [UnitPriceRial]");
            table.HasCheckConstraint(
                "CK_OrderLines_OrderDiscountRial", "[OrderDiscountRial] >= 0 AND [OrderDiscountRial] <= [LineTotalRial]");
        });
        builder.HasKey(l => l.Id);
        builder.HasAlternateKey(l => new { l.TenantId, l.Id });

        builder.Property(l => l.ProductName).HasMaxLength(ShopProductInput.NameMaxLength).IsRequired();
        builder.Property(l => l.ColorName).HasMaxLength(ShopProductInput.NameMaxLength);
        builder.Property(l => l.SizeName).HasMaxLength(SizeNames.MaxLength);
        builder.Property(l => l.Measures).HasMaxLength(MeasureValues.MaxLength);
        builder.Property(l => l.ListPriceRial).HasPrecision(18, 0);
        builder.Property(l => l.UnitPriceRial).HasPrecision(18, 0);
        builder.Property(l => l.Quantity).HasPrecision(9, 2);
        builder.Property(l => l.LineTotalRial).HasPrecision(18, 0);
        builder.Property(l => l.OrderDiscountRial).HasPrecision(18, 0);
        builder.Ignore(l => l.NetRial);

        builder.HasOne<Order>()
            .WithMany(o => o.Lines)
            .HasForeignKey(l => new { l.TenantId, l.OrderId })
            .HasPrincipalKey(o => new { o.TenantId, o.Id })
            .OnDelete(DeleteBehavior.Cascade);

        // What was ordered cannot be deleted.
        builder.HasOne<ShopProduct>()
            .WithMany()
            .HasForeignKey(l => new { l.TenantId, l.ProductId })
            .HasPrincipalKey(p => new { p.TenantId, p.Id })
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<ShopProductVariant>()
            .WithMany()
            .HasForeignKey(l => new { l.TenantId, l.VariantId })
            .HasPrincipalKey(v => new { v.TenantId, v.Id })
            .OnDelete(DeleteBehavior.NoAction);

        // A discount with orders can only be ended.
        builder.HasOne<Discount>()
            .WithMany()
            .HasForeignKey(l => new { l.TenantId, l.DiscountId })
            .HasPrincipalKey(d => new { d.TenantId, d.Id })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.NoAction);


        // What the reports read of every line of a year. A line is never changed, so this costs only space.
        builder.HasIndex(l => new { l.TenantId, l.OrderId, l.LineNumber })
            .IncludeProperties(l => new
            {
                l.ProductId,
                l.VariantId,
                l.ProductName,
                l.ColorName,
                l.SizeName,
                l.SaleUnit,
                l.Quantity,
                l.LineTotalRial,
                l.OrderDiscountRial,
            });
        builder.HasIndex(l => new { l.TenantId, l.DiscountId }).HasFilter("[DiscountId] IS NOT NULL")
            .IncludeProperties(l => new { l.OrderId, l.LineTotalRial, l.OrderDiscountRial });
    }
}
