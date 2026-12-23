using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class BuyerSessionConfiguration : IEntityTypeConfiguration<BuyerSession>
{
    public void Configure(EntityTypeBuilder<BuyerSession> builder)
    {
        builder.ToTable("BuyerSessions", Schemas.Shop);
        builder.HasKey(s => s.Id);

        builder.Property(s => s.TokenHash).HasMaxLength(BuyerSessions.TokenHashLength).IsRequired();

        builder.HasOne<Buyer>()
            .WithMany()
            .HasForeignKey(s => new { s.TenantId, s.BuyerId })
            .HasPrincipalKey(b => new { b.TenantId, b.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(s => new { s.TenantId, s.TokenHash }).IsUnique();
        builder.HasIndex(s => new { s.TenantId, s.BuyerId });
    }
}
