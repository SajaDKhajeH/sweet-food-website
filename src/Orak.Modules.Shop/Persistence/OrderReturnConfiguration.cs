using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class OrderReturnConfiguration : IEntityTypeConfiguration<OrderReturn>
{
    public void Configure(EntityTypeBuilder<OrderReturn> builder)
    {
        builder.ToTable("OrderReturns", Schemas.Shop, table =>
        {
            table.HasCheckConstraint("CK_OrderReturns_Reason", "[Reason] BETWEEN 1 AND 6");
            table.HasCheckConstraint("CK_OrderReturns_AmountRial", "[AmountRial] >= 0");
            table.HasCheckConstraint("CK_OrderReturns_OffRestRial", "[OffRestRial] >= 0 AND [OffRestRial] <= [AmountRial]");
        });
        builder.HasKey(r => r.Id);
        builder.HasAlternateKey(r => new { r.TenantId, r.Id });

        builder.Property(r => r.Note).HasMaxLength(OrderService.TextMaxLength);
        builder.Property(r => r.AmountRial).HasPrecision(18, 0);
        builder.Property(r => r.OffRestRial).HasPrecision(18, 0);
        builder.Property(r => r.RefundReference).HasMaxLength(OrderService.TrackingCodeMaxLength);

        // Money is not deleted with an order.
        builder.HasOne<Order>()
            .WithMany()
            .HasForeignKey(r => new { r.TenantId, r.OrderId })
            .HasPrincipalKey(o => new { o.TenantId, o.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(r => new { r.TenantId, r.OrderId });
        builder.HasIndex(r => new { r.TenantId, r.CreatedAt });
        builder.HasIndex(r => new { r.TenantId, r.RefundedAt, r.OrderId }).IncludeProperties(r => new { r.AmountRial, r.OffRestRial });
    }
}
