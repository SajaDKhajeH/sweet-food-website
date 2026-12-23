using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Discounts;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class DiscountConfiguration : IEntityTypeConfiguration<Discount>
{
    public void Configure(EntityTypeBuilder<Discount> builder)
    {
        builder.ToTable("Discounts", Schemas.Shop, table =>
        {
            table.HasCheckConstraint("CK_Discounts_Kind", "[Kind] BETWEEN 1 AND 4");
            table.HasCheckConstraint("CK_Discounts_Scope", "[Scope] BETWEEN 1 AND 3");
            table.HasCheckConstraint("CK_Discounts_Code", "([Kind] = 4 AND [Code] IS NOT NULL) OR ([Kind] <> 4 AND [Code] IS NULL)");
            table.HasCheckConstraint("CK_Discounts_SaleUnit", "([Kind] = 2 AND [SaleUnit] IS NOT NULL AND [SaleUnit] IN (1, 2)) OR ([Kind] <> 2 AND [SaleUnit] IS NULL)");
            table.HasCheckConstraint(
                "CK_Discounts_Value",
                "([Kind] = 2 AND [ValueKind] = 1 AND [Value] IS NULL)"
                + " OR ([Kind] <> 2 AND [ValueKind] = 1 AND [Value] IS NOT NULL AND [Value] > 0 AND [Value] <= 90)"
                + " OR ([Kind] <> 2 AND [ValueKind] = 2 AND [Value] IS NOT NULL AND [Value] > 0)"
                + " OR ([Kind] = 4 AND [ValueKind] = 3 AND [Value] IS NULL)");
            table.HasCheckConstraint("CK_Discounts_EndsAt", "[EndsAt] > [StartsAt]");
            table.HasCheckConstraint(
                "CK_Discounts_Limits",
                "[MaxAmountRial] > 0 AND [MinGoodsRial] > 0 AND [MaxUses] > 0 AND [MaxUsesPerBuyer] > 0");
        });
        builder.HasKey(d => d.Id);
        builder.HasAlternateKey(d => new { d.TenantId, d.Id });

        builder.Property(d => d.Name).HasMaxLength(DiscountInput.NameMaxLength).IsRequired();
        builder.Property(d => d.Value).HasPrecision(18, 0);
        builder.Property(d => d.MaxAmountRial).HasPrecision(18, 0);
        builder.Property(d => d.MinGoodsRial).HasPrecision(18, 0);
        builder.Property(d => d.Code).HasMaxLength(DiscountCode.MaxLength).IsUnicode(false);
        builder.Property(d => d.BuyerMobile).HasMaxLength(11);

        builder.HasIndex(d => new { d.TenantId, d.Code }).IsUnique().HasFilter("[Code] IS NOT NULL");
        builder.HasIndex(d => new { d.TenantId, d.Kind, d.IsActive, d.EndsAt });
    }
}
