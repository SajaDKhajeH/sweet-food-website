using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class DiscountTargetConfiguration : IEntityTypeConfiguration<DiscountTarget>
{
    public void Configure(EntityTypeBuilder<DiscountTarget> builder)
    {
        builder.ToTable("DiscountTargets", Schemas.Shop, table => table.HasCheckConstraint(
            "CK_DiscountTargets_One",
            "([CategoryId] IS NULL AND [ProductId] IS NOT NULL) OR ([CategoryId] IS NOT NULL AND [ProductId] IS NULL)"));
        builder.HasKey(t => t.Id);

        builder.HasOne<Discount>()
            .WithMany(d => d.Targets)
            .HasForeignKey(t => new { t.TenantId, t.DiscountId })
            .HasPrincipalKey(d => new { d.TenantId, d.Id })
            .OnDelete(DeleteBehavior.Cascade);

        // What is deleted has no discount any more. A discount that loses its last target is for nothing, not for all.
        builder.HasOne<ShopCategory>()
            .WithMany()
            .HasForeignKey(t => new { t.TenantId, t.CategoryId })
            .HasPrincipalKey(c => new { c.TenantId, c.Id })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ShopProduct>()
            .WithMany()
            .HasForeignKey(t => new { t.TenantId, t.ProductId })
            .HasPrincipalKey(p => new { p.TenantId, p.Id })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(t => new { t.TenantId, t.DiscountId });
        builder.HasIndex(t => new { t.TenantId, t.CategoryId });
        builder.HasIndex(t => new { t.TenantId, t.ProductId });
    }
}
