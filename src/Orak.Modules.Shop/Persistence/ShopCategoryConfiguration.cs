using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Persistence;

internal sealed class ShopCategoryConfiguration : IEntityTypeConfiguration<ShopCategory>
{
    public void Configure(EntityTypeBuilder<ShopCategory> builder)
    {
        builder.ToTable("ShopCategories", Schemas.Shop, table =>
            table.HasCheckConstraint("CK_ShopCategories_Status", "[Status] IN (1, 2, 3)"));
        builder.HasKey(c => c.Id);
        builder.HasAlternateKey(c => new { c.TenantId, c.Id });

        builder.Property(c => c.Name).HasMaxLength(ShopCategoryInput.NameMaxLength).IsRequired();
        builder.Property(c => c.Slug).HasMaxLength(Slug.MaxLength).IsRequired();
        builder.Property(c => c.SeoTitle).HasMaxLength(ShopCategoryInput.NameMaxLength);
        builder.Property(c => c.SeoDescription).HasMaxLength(ShopCategoryInput.TextMaxLength);

        builder.HasIndex(c => new { c.TenantId, c.Slug }).IsUnique();
        builder.HasIndex(c => new { c.TenantId, c.Status, c.SortOrder });
    }
}
