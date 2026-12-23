using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class ShippingMethodConfiguration : IEntityTypeConfiguration<ShippingMethod>
{
    public void Configure(EntityTypeBuilder<ShippingMethod> builder)
    {
        builder.ToTable("ShippingMethods", Schemas.Shop, table =>
        {
            table.HasCheckConstraint("CK_ShippingMethods_PriceRial", "[PriceRial] >= 0");
            table.HasCheckConstraint("CK_ShippingMethods_IsPaidToCarrier", "[IsPaidToCarrier] = 0 OR [PriceRial] = 0");
            table.HasCheckConstraint(
                "CK_ShippingMethods_FreeFromRial", "[FreeFromRial] IS NULL OR ([FreeFromRial] > 0 AND [IsPaidToCarrier] = 0)");
        });
        builder.HasKey(m => m.Id);

        builder.Property(m => m.Name).HasMaxLength(ShippingMethodInput.NameMaxLength).IsRequired();
        builder.Property(m => m.Description).HasMaxLength(ShippingMethodInput.TextMaxLength);
        builder.Property(m => m.PriceRial).HasPrecision(18, 0);
        builder.Property(m => m.FreeFromRial).HasPrecision(18, 0);

        builder.HasIndex(m => new { m.TenantId, m.IsActive, m.SortOrder });
    }
}
