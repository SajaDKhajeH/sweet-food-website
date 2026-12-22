using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Shop.Persistence;

internal sealed class StorePageConfiguration : IEntityTypeConfiguration<StorePage>
{
    public void Configure(EntityTypeBuilder<StorePage> builder)
    {
        builder.ToTable("StorePages", Schemas.Shop, table =>
            table.HasCheckConstraint("CK_StorePages_Status", "[Status] IN (1, 2, 3)"));
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Title).HasMaxLength(StorePageInput.TitleMaxLength).IsRequired();
        builder.Property(p => p.Slug).HasMaxLength(Slug.MaxLength).IsRequired();
        builder.Property(p => p.SeoTitle).HasMaxLength(StorePageInput.TitleMaxLength);
        builder.Property(p => p.SeoDescription).HasMaxLength(StorePageInput.TextMaxLength);

        builder.HasIndex(p => new { p.TenantId, p.Slug }).IsUnique();
        builder.HasIndex(p => new { p.TenantId, p.Status, p.SortOrder });
    }
}
