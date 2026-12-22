using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Persistence;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders", Schemas.Shop, table =>
        {
            table.HasCheckConstraint("CK_Orders_Status", "[Status] BETWEEN 1 AND 7");
            table.HasCheckConstraint("CK_Orders_TotalRial", "[TotalRial] = [ItemsTotalRial] + [ShippingPriceRial]");
        });
        builder.HasKey(o => o.Id);
        builder.HasAlternateKey(o => new { o.TenantId, o.Id });

        builder.Property(o => o.ReferenceCode).HasMaxLength(ReferenceCode.MaxLength).IsRequired();
        builder.Property(o => o.AccessToken).HasMaxLength(CheckoutService.AccessTokenLength).IsRequired();
        builder.Property(o => o.FullName).HasMaxLength(CheckoutInput.NameMaxLength).IsRequired();
        builder.Property(o => o.Mobile).HasMaxLength(11).IsRequired();
        builder.Property(o => o.Province).HasMaxLength(CheckoutInput.NameMaxLength).IsRequired();
        builder.Property(o => o.City).HasMaxLength(CheckoutInput.NameMaxLength).IsRequired();
        builder.Property(o => o.Address).HasMaxLength(CheckoutInput.TextMaxLength).IsRequired();
        builder.Property(o => o.PostalCode).HasMaxLength(CheckoutInput.PostalCodeLength).IsRequired();
        builder.Property(o => o.BuyerNote).HasMaxLength(CheckoutInput.TextMaxLength);
        builder.Property(o => o.ShippingMethodName).HasMaxLength(ShippingMethodInput.NameMaxLength).IsRequired();
        builder.Property(o => o.ShippingPriceRial).HasPrecision(18, 0);
        builder.Property(o => o.ItemsTotalRial).HasPrecision(18, 0);
        builder.Property(o => o.TotalRial).HasPrecision(18, 0);
        builder.Property(o => o.TrackingCode).HasMaxLength(OrderService.TrackingCodeMaxLength);
        builder.Property(o => o.IpHash).HasMaxLength(64);
        builder.Property(o => o.RowVersion).IsRowVersion();

        builder.HasIndex(o => new { o.TenantId, o.ReferenceCode }).IsUnique();
        builder.HasIndex(o => new { o.TenantId, o.AccessToken }).IsUnique();
        builder.HasIndex(o => new { o.TenantId, o.CheckoutId }).IsUnique();
        builder.HasIndex(o => new { o.TenantId, o.Status, o.CreatedAt }).IsDescending(false, false, true);
        builder.HasIndex(o => new { o.TenantId, o.Mobile });
    }
}
