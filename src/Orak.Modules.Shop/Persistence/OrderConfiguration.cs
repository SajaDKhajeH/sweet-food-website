using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Discounts;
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
            table.HasCheckConstraint("CK_Orders_TotalRial", "[TotalRial] = [ItemsTotalRial] - [DiscountRial] + [ShippingPriceRial]");
            table.HasCheckConstraint(
                "CK_Orders_DiscountRial", "[DiscountRial] >= 0 AND [DiscountRial] <= [ItemsTotalRial] AND [ShippingDiscountRial] >= 0");
            table.HasCheckConstraint("CK_Orders_RestRial", "[RestRial] >= 0 AND ([RestRial] = 0 OR [RestRial] < [TotalRial])");
            table.HasCheckConstraint("CK_Orders_KeptRial", "[KeptRial] >= 0 AND [KeptRial] <= [TotalRial]");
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
        builder.Property(o => o.DiscountRial).HasPrecision(18, 0);
        builder.Property(o => o.ShippingDiscountRial).HasPrecision(18, 0);
        builder.Property(o => o.DiscountCode).HasMaxLength(DiscountCode.MaxLength).IsUnicode(false);
        builder.Property(o => o.CartDiscountName).HasMaxLength(DiscountInput.NameMaxLength);
        builder.Property(o => o.TotalRial).HasPrecision(18, 0);
        builder.Property(o => o.RestRial).HasPrecision(18, 0);
        builder.Property(o => o.KeptRial).HasPrecision(18, 0);
        builder.Property(o => o.TrackingCode).HasMaxLength(OrderService.TrackingCodeMaxLength);
        builder.Property(o => o.IpHash).HasMaxLength(64);
        builder.Property(o => o.RowVersion).IsRowVersion();

        builder.HasOne<Buyer>()
            .WithMany()
            .HasForeignKey(o => new { o.TenantId, o.BuyerId })
            .HasPrincipalKey(b => new { b.TenantId, b.Id })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.NoAction);

        // A discount with orders can only be ended.
        builder.HasOne<Discount>()
            .WithMany()
            .HasForeignKey(o => new { o.TenantId, o.CodeDiscountId })
            .HasPrincipalKey(d => new { d.TenantId, d.Id })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Discount>()
            .WithMany()
            .HasForeignKey(o => new { o.TenantId, o.CartDiscountId })
            .HasPrincipalKey(d => new { d.TenantId, d.Id })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(o => new { o.TenantId, o.ReferenceCode }).IsUnique();
        builder.HasIndex(o => new { o.TenantId, o.AccessToken }).IsUnique();
        builder.HasIndex(o => new { o.TenantId, o.CheckoutId }).IsUnique();
        builder.HasIndex(o => new { o.TenantId, o.Status, o.CreatedAt }).IsDescending(false, false, true);
        builder.HasIndex(o => new { o.TenantId, o.CreatedAt }).IsDescending(false, true)
            .IncludeProperties(o => o.ReferenceCode);
        builder.HasIndex(o => new { o.TenantId, o.PaidAt }).HasFilter("[PaidAt] IS NOT NULL")
            .IncludeProperties(o => new { o.Status, o.Source, o.ItemsTotalRial, o.DiscountRial });
        builder.HasIndex(o => new { o.TenantId, o.Mobile })
            .IncludeProperties(o => new { o.PaidAt, o.Status, o.ItemsTotalRial, o.DiscountRial });
        builder.HasIndex(o => new { o.TenantId, o.BuyerId });

        // Few of all orders: those whose rest is not paid.
        builder.HasIndex(o => new { o.TenantId, o.Status }, "IX_Orders_Rest").HasFilter("[RestRial] > 0")
            .IncludeProperties(o => o.RestRial);
        builder.HasIndex(o => new { o.TenantId, o.CodeDiscountId }).HasFilter("[CodeDiscountId] IS NOT NULL")
            .IncludeProperties(o => new { o.Status, o.PaidAt, o.ItemsTotalRial, o.DiscountRial });
        builder.HasIndex(o => new { o.TenantId, o.CartDiscountId }).HasFilter("[CartDiscountId] IS NOT NULL")
            .IncludeProperties(o => new { o.Status, o.PaidAt, o.ItemsTotalRial, o.DiscountRial });
    }
}
