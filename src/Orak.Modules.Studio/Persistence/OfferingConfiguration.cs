using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Studio.Domain;
using Orak.Modules.Studio.Services;
using Orak.Persistence;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Studio.Persistence;

internal sealed class OfferingConfiguration : IEntityTypeConfiguration<Offering>
{
    public void Configure(EntityTypeBuilder<Offering> builder)
    {
        builder.ToTable("Offerings", Schemas.Studio, table =>
            table.HasCheckConstraint("CK_Offerings_Status", "[Status] IN (1, 2, 3)"));
        builder.HasKey(o => o.Id);
        builder.HasAlternateKey(o => new { o.TenantId, o.Id });
        builder.Ignore(o => o.Label);

        builder.Property(o => o.Title).HasMaxLength(StudioText.TitleMaxLength).IsRequired();
        builder.Property(o => o.Slug).HasMaxLength(Slug.MaxLength).IsRequired();
        builder.Property(o => o.Summary).HasMaxLength(StudioText.TextMaxLength);
        builder.Property(o => o.PriceText).HasMaxLength(StudioText.TitleMaxLength);
        builder.Property(o => o.SeoTitle).HasMaxLength(StudioText.TitleMaxLength);
        builder.Property(o => o.SeoDescription).HasMaxLength(StudioText.TextMaxLength);

        builder.HasIndex(o => new { o.TenantId, o.Slug }).IsUnique();
        builder.HasIndex(o => new { o.TenantId, o.Status, o.SortOrder });
    }
}
