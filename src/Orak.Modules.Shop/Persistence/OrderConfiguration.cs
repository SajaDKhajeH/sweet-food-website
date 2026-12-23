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
            table.HasCheckConstraint("CK_Orders_Source", "[Source] BETWEEN 1 AND 3");
            table.HasCheckConstraint("CK_Orders_CancelReason", "[CancelReason] BETWEEN 1 AND 4");
            table.HasCheckConstraint("CK_Orders_TotalRial", "[TotalRial] = [ItemsTotalRial] + [ShippingPriceRial]");
        });
        builder.HasKey(o => o.Id);
        builder.HasAlternateKey(o => new { o.TenantId, o.Id });

        builder.Property(o => o.ReferenceCode).HasMaxLength(ReferenceCode.MaxLength).IsRequired();
        builder.Property(o => o.AccessToken).HasMaxLength(CheckoutService.AccessTokenLength).IsRequired();
        builder.Property(o => o.FullName).HasMaxLength(RecipientInput.NameMaxLength).IsRequired();
        builder.Property(o => o.Mobile).HasMaxLength(11).IsRequired();
        builder.Property(o => o.Province).HasMaxLength(RecipientInput.NameMaxLength).IsRequired();
        builder.Property(o => o.City).HasMaxLength(RecipientInput.NameMaxLength).IsRequired();
        builder.Property(o => o.Address).HasMaxLength(RecipientInput.TextMaxLength).IsRequired();
        builder.Property(o => o.PostalCode).HasMaxLength(RecipientInput.PostalCodeLength).IsRequired();
        builder.Property(o => o.BuyerNote).HasMaxLength(RecipientInput.TextMaxLength);
        builder.Property(o => o.ShippingMethodName).HasMaxLength(ShippingMethodInput.NameMaxLength).IsRequired();
        builder.Property(o => o.ShippingPriceRial).HasPrecision(18, 0);
        builder.Property(o => o.ItemsTotalRial).HasPrecision(18, 0);
        builder.Property(o => o.TotalRial).HasPrecision(18, 0);
        builder.Property(o => o.TrackingCode).HasMaxLength(OrderService.TrackingCodeMaxLength);
        builder.Property(o => o.IpHash).HasMaxLength(64);
        builder.Property(o => o.RowVersion).IsRowVersion();

        builder.HasOne<Buyer>()
            .WithMany()
            .HasForeignKey(o => new { o.TenantId, o.BuyerId })
            .HasPrincipalKey(b => new { b.TenantId, b.Id })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(o => new { o.TenantId, o.ReferenceCode }).IsUnique();
        builder.HasIndex(o => new { o.TenantId, o.AccessToken }).IsUnique();
        builder.HasIndex(o => new { o.TenantId, o.CheckoutId }).IsUnique();
        builder.HasIndex(o => new { o.TenantId, o.Status, o.CreatedAt }).IsDescending(false, false, true);
        builder.HasIndex(o => new { o.TenantId, o.PaidAt }).HasFilter("[PaidAt] IS NOT NULL");
        builder.HasIndex(o => new { o.TenantId, o.Mobile });
        builder.HasIndex(o => new { o.TenantId, o.BuyerId });
    }
}
