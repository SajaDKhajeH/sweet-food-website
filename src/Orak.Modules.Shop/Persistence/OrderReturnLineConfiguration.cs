using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class OrderReturnLineConfiguration : IEntityTypeConfiguration<OrderReturnLine>
{
    public void Configure(EntityTypeBuilder<OrderReturnLine> builder)
    {
        builder.ToTable("OrderReturnLines", Schemas.Shop, table =>
        {
            table.HasCheckConstraint("CK_OrderReturnLines_Quantity", "[Quantity] > 0");
            table.HasCheckConstraint("CK_OrderReturnLines_AmountRial", "[AmountRial] >= 0");
        });
        builder.HasKey(l => l.Id);

        builder.Property(l => l.Quantity).HasPrecision(9, 2);
        builder.Property(l => l.AmountRial).HasPrecision(18, 0);

        builder.HasOne<OrderReturn>()
            .WithMany(r => r.Lines)
            .HasForeignKey(l => new { l.TenantId, l.OrderReturnId })
            .HasPrincipalKey(r => new { r.TenantId, r.Id })
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<OrderLine>()
            .WithMany()
            .HasForeignKey(l => new { l.TenantId, l.OrderLineId })
            .HasPrincipalKey(l => new { l.TenantId, l.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(l => new { l.TenantId, l.OrderReturnId });
        builder.HasIndex(l => new { l.TenantId, l.OrderLineId });
    }
}
