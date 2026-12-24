using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class ShopProductMatchConfiguration : IEntityTypeConfiguration<ShopProductMatch>
{
    public void Configure(EntityTypeBuilder<ShopProductMatch> builder)
    {
        builder.ToTable("ShopProductMatches", Schemas.Shop, table =>
            table.HasCheckConstraint("CK_ShopProductMatches_Other", "[MatchedProductId] <> [ProductId]"));
        builder.HasKey(m => m.Id);

        builder.HasOne<ShopProduct>()
            .WithMany(p => p.Matches)
            .HasForeignKey(m => new { m.TenantId, m.ProductId })
            .HasPrincipalKey(p => new { p.TenantId, p.Id })
            .OnDelete(DeleteBehavior.Cascade);

        // SQL Server allows one cascade only: the service removes these before it deletes a product.
        builder.HasOne<ShopProduct>()
            .WithMany()
            .HasForeignKey(m => new { m.TenantId, m.MatchedProductId })
            .HasPrincipalKey(p => new { p.TenantId, p.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(m => new { m.TenantId, m.ProductId, m.SortOrder }).IncludeProperties(m => m.MatchedProductId);
        builder.HasIndex(m => new { m.TenantId, m.MatchedProductId });
    }
}
