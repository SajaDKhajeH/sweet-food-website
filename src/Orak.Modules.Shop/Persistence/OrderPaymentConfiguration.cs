using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;
using Orak.Modules.Shop.Services;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class OrderPaymentConfiguration : IEntityTypeConfiguration<OrderPayment>
{
    public void Configure(EntityTypeBuilder<OrderPayment> builder)
    {
        builder.ToTable("OrderPayments", Schemas.Shop, table =>
            table.HasCheckConstraint("CK_OrderPayments_Status", "[Status] BETWEEN 1 AND 3"));
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Gateway).HasMaxLength(20).IsRequired();
        builder.Property(p => p.GatewayReference).HasMaxLength(PaymentStart.MaxReferenceLength).IsRequired();
        builder.Property(p => p.GatewayToken).HasMaxLength(PaymentStart.MaxTokenLength);
        builder.Property(p => p.GatewayReturn).HasMaxLength(IPaymentGateway.MaxReturnDataLength);
        builder.Property(p => p.AmountRial).HasPrecision(18, 0);
        builder.Property(p => p.BankReference).HasMaxLength(PaymentVerification.MaxBankReferenceLength);

        builder.Property(p => p.ReviewNote).HasMaxLength(OrderService.TextMaxLength);
        builder.Property(p => p.RefundAmountRial).HasPrecision(18, 0);
        builder.Property(p => p.RefundReference).HasMaxLength(OrderService.TrackingCodeMaxLength);
        builder.Property(p => p.RefundNote).HasMaxLength(OrderService.TextMaxLength);

        // Money is not deleted with an order.
        builder.HasOne<Order>()
            .WithMany()
            .HasForeignKey(p => new { p.TenantId, p.OrderId })
            .HasPrincipalKey(o => new { o.TenantId, o.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(p => new { p.TenantId, p.GatewayReference }).IsUnique();

        // Few of all payments, but looked for by every page of the panel: what has to go back, and what nobody answered.
        builder.HasIndex(p => new { p.TenantId, p.RefundedAt, p.OrderId }).HasFilter("[RequiresRefund] = 1")
            .IncludeProperties(p => new { p.AmountRial, p.RefundAmountRial });
        builder.HasIndex(p => new { p.TenantId, p.OrderId }, "IX_OrderPayments_GivenUp").HasFilter("[GivenUpAt] IS NOT NULL")
            .IncludeProperties(p => new { p.Status, p.GivenUpAt, p.ReviewedAt });

        // For the report about the payments of a period.
        builder.HasIndex(p => new { p.TenantId, p.VerifiedAt }).HasFilter("[VerifiedAt] IS NOT NULL")
            .IncludeProperties(p => new { p.OrderId, p.Status, p.Gateway, p.BankReference, p.AmountRial });
        builder.HasIndex(p => new { p.TenantId, p.NextCheckAt }).HasFilter("[NextCheckAt] IS NOT NULL");
        builder.HasIndex(p => new { p.TenantId, p.DeliveryReportAt }).HasFilter("[DeliveryReportAt] IS NOT NULL");

        // The database, too, lets one payment only pay an order, and one the rest of it.
        builder.HasIndex(p => new { p.TenantId, p.OrderId, p.IsRest }, "UX_OrderPayments_Paid")
            .IsUnique()
            .HasFilter("[Status] = 2 AND [RequiresRefund] = 0");
        builder.HasIndex(p => new { p.TenantId, p.OrderId });
    }
}
