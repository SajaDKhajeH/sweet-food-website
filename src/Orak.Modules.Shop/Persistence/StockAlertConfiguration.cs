using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class StockAlertConfiguration : IEntityTypeConfiguration<StockAlert>
{
    public void Configure(EntityTypeBuilder<StockAlert> builder)
    {
        builder.ToTable("StockAlerts", Schemas.Shop);
        builder.HasKey(a => a.Id);

        builder.Property(a => a.Mobile).HasMaxLength(11).IsUnicode(false).IsRequired();
        builder.Property(a => a.IpHash).HasMaxLength(64).IsUnicode(false);

        builder.HasOne<ShopProductVariant>()
            .WithMany()
            .HasForeignKey(a => new { a.TenantId, a.VariantId })
            .HasPrincipalKey(v => new { v.TenantId, v.Id })
            .OnDelete(DeleteBehavior.Cascade);

        // Nobody gets the same message twice.
        builder.HasIndex(a => new { a.TenantId, a.VariantId, a.Mobile }).IsUnique();
        builder.HasIndex(a => new { a.TenantId, a.CreatedAt }).IncludeProperties(a => new { a.Mobile, a.IpHash });
    }
}
