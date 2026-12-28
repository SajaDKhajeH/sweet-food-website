using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class BuyerFavoriteConfiguration : IEntityTypeConfiguration<BuyerFavorite>
{
    public void Configure(EntityTypeBuilder<BuyerFavorite> builder)
    {
        builder.ToTable("BuyerFavorites", Schemas.Shop);
        builder.HasKey(f => f.Id);

        builder.HasOne<Buyer>()
            .WithMany()
            .HasForeignKey(f => new { f.TenantId, f.BuyerId })
            .HasPrincipalKey(b => new { b.TenantId, b.Id })
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ShopProduct>()
            .WithMany()
            .HasForeignKey(f => new { f.TenantId, f.ProductId })
            .HasPrincipalKey(p => new { p.TenantId, p.Id })
            .OnDelete(DeleteBehavior.Cascade);

        // At most FavoriteList.MaxCount rows of a buyer, so they are sorted without an index of their own.
        builder.HasIndex(f => new { f.TenantId, f.BuyerId, f.ProductId }).IsUnique().IncludeProperties(f => f.AddedAt);
        builder.HasIndex(f => new { f.TenantId, f.ProductId });
    }
}
