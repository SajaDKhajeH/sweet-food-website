using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class BuyerConfiguration : IEntityTypeConfiguration<Buyer>
{
    public void Configure(EntityTypeBuilder<Buyer> builder)
    {
        builder.ToTable("Buyers", Schemas.Shop);
        builder.HasKey(b => b.Id);
        builder.HasAlternateKey(b => new { b.TenantId, b.Id });

        builder.Property(b => b.Mobile).HasMaxLength(11).IsRequired();

        builder.HasIndex(b => new { b.TenantId, b.Mobile }).IsUnique();
    }
}
