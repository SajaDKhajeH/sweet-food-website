using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class DiscountTierConfiguration : IEntityTypeConfiguration<DiscountTier>
{
    public void Configure(EntityTypeBuilder<DiscountTier> builder)
    {
        builder.ToTable("DiscountTiers", Schemas.Shop, table =>
        {
            table.HasCheckConstraint("CK_DiscountTiers_FromQuantity", "[FromQuantity] > 0");
            table.HasCheckConstraint("CK_DiscountTiers_Percent", "[Percent] > 0 AND [Percent] <= 90");
        });
        builder.HasKey(t => t.Id);

        builder.Property(t => t.FromQuantity).HasPrecision(9, 2);
        builder.Property(t => t.Percent).HasPrecision(5, 0);

        builder.HasOne<Discount>()
            .WithMany(d => d.Tiers)
            .HasForeignKey(t => new { t.TenantId, t.DiscountId })
            .HasPrincipalKey(d => new { d.TenantId, d.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(t => new { t.TenantId, t.DiscountId, t.FromQuantity }).IsUnique();
    }
}
