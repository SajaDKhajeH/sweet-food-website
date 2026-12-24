using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class OrderEventConfiguration : IEntityTypeConfiguration<OrderEvent>
{
    public void Configure(EntityTypeBuilder<OrderEvent> builder)
    {
        builder.ToTable("OrderEvents", Schemas.Shop, table =>
            table.HasCheckConstraint("CK_OrderEvents_Kind", "[Kind] BETWEEN 1 AND 16"));
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Note).HasMaxLength(OrderService.TextMaxLength);

        builder.HasOne<Order>()
            .WithMany()
            .HasForeignKey(e => new { e.TenantId, e.OrderId })
            .HasPrincipalKey(o => new { o.TenantId, o.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(e => new { e.TenantId, e.OrderId });

        // For the reports: what was cancelled or shipped in a period.
        builder.HasIndex(e => new { e.TenantId, e.Kind, e.CreatedAt }).IncludeProperties(e => e.OrderId);
    }
}
