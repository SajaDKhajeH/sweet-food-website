using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Studio.Domain;
using Orak.Modules.Studio.Services;
using Orak.Persistence;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Studio.Persistence;

internal sealed class PortfolioItemConfiguration : IEntityTypeConfiguration<PortfolioItem>
{
    public void Configure(EntityTypeBuilder<PortfolioItem> builder)
    {
        builder.ToTable("PortfolioItems", Schemas.Studio, table =>
            table.HasCheckConstraint("CK_PortfolioItems_Status", "[Status] IN (1, 2, 3)"));
        builder.HasKey(p => p.Id);
        builder.HasAlternateKey(p => new { p.TenantId, p.Id });
        builder.Ignore(p => p.Label);

        builder.Property(p => p.Title).HasMaxLength(StudioText.TitleMaxLength).IsRequired();
        builder.Property(p => p.Slug).HasMaxLength(Slug.MaxLength).IsRequired();
        builder.Property(p => p.Summary).HasMaxLength(StudioText.TextMaxLength);
        builder.Property(p => p.Place).HasMaxLength(StudioText.ShortMaxLength);
        builder.Property(p => p.DateText).HasMaxLength(StudioText.ShortMaxLength);
        builder.Property(p => p.SeoTitle).HasMaxLength(StudioText.TitleMaxLength);
        builder.Property(p => p.SeoDescription).HasMaxLength(StudioText.TextMaxLength);

        builder.HasOne<Offering>()
            .WithMany()
            .HasForeignKey(p => new { p.TenantId, p.OfferingId })
            .HasPrincipalKey(o => new { o.TenantId, o.Id })
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Film>()
            .WithMany()
            .HasForeignKey(p => new { p.TenantId, p.FilmId })
            .HasPrincipalKey(f => new { f.TenantId, f.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(p => new { p.TenantId, p.Slug }).IsUnique();
        builder.HasIndex(p => new { p.TenantId, p.Status, p.SortOrder });
        builder.HasIndex(p => new { p.TenantId, p.OfferingId });
        builder.HasIndex(p => new { p.TenantId, p.FilmId });
    }
}
