using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class BuyerAddressConfiguration : IEntityTypeConfiguration<BuyerAddress>
{
    public void Configure(EntityTypeBuilder<BuyerAddress> builder)
    {
        builder.ToTable("BuyerAddresses", Schemas.Shop);
        builder.HasKey(a => a.Id);

        builder.Property(a => a.FullName).HasMaxLength(RecipientInput.NameMaxLength).IsRequired();
        builder.Property(a => a.Mobile).HasMaxLength(11).IsRequired();
        builder.Property(a => a.Province).HasMaxLength(RecipientInput.NameMaxLength).IsRequired();
        builder.Property(a => a.City).HasMaxLength(RecipientInput.NameMaxLength).IsRequired();
        builder.Property(a => a.Address).HasMaxLength(RecipientInput.TextMaxLength).IsRequired();
        builder.Property(a => a.PostalCode).HasMaxLength(RecipientInput.PostalCodeLength).IsRequired();

        builder.HasOne<Buyer>()
            .WithMany()
            .HasForeignKey(a => new { a.TenantId, a.BuyerId })
            .HasPrincipalKey(b => new { b.TenantId, b.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(a => new { a.TenantId, a.BuyerId, a.LastUsedAt });
    }
}
