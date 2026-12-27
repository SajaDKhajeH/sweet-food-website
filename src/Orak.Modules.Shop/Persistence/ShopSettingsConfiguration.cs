using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class ShopSettingsConfiguration : IEntityTypeConfiguration<ShopSettings>
{
    public void Configure(EntityTypeBuilder<ShopSettings> builder)
    {
        builder.ToTable("ShopSettings", Schemas.Shop, table =>
        {
            table.HasCheckConstraint("CK_ShopSettings_LowStockQuantity", "[LowStockQuantity] > 0");
            table.HasCheckConstraint("CK_ShopSettings_DepositPercent", "[DepositPercent] BETWEEN 10 AND 90");
        });
        builder.HasKey(s => s.Id);

        builder.Property(s => s.HeroTitle).HasMaxLength(ShopSettingsInput.NameMaxLength);
        builder.Property(s => s.HeroText).HasMaxLength(ShopSettingsInput.TextMaxLength);

        builder.Property(s => s.GatewayCredentialsProtected).HasMaxLength(1000);

        // Four codes of up to 100 characters, encrypted.
        builder.Property(s => s.SnappPayCredentialsProtected).HasMaxLength(4000);
        builder.Property(s => s.DigipayCredentialsProtected).HasMaxLength(4000);
        builder.Property(s => s.ENamadId).HasMaxLength(ShopSettingsInput.CodeMaxLength);
        builder.Property(s => s.ENamadCode).HasMaxLength(ShopSettingsInput.CodeMaxLength);
        builder.Property(s => s.ENamadProof).HasMaxLength(ShopSettingsInput.CodeMaxLength);
        builder.Property(s => s.LowStockQuantity).HasPrecision(9, 2);
        builder.Property(s => s.RowVersion).IsRowVersion();

        builder.HasIndex(s => s.TenantId).IsUnique();
    }
}
