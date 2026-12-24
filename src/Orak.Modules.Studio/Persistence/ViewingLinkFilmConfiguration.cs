using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;

namespace Orak.Modules.Studio.Persistence;

internal sealed class ViewingLinkFilmConfiguration : IEntityTypeConfiguration<ViewingLinkFilm>
{
    public void Configure(EntityTypeBuilder<ViewingLinkFilm> builder)
    {
        builder.ToTable("ViewingLinkFilms", Schemas.Studio);
        builder.HasKey(f => f.Id);

        builder.HasOne<ViewingLink>()
            .WithMany(l => l.Films)
            .HasForeignKey(f => new { f.TenantId, f.LinkId })
            .HasPrincipalKey(l => new { l.TenantId, l.Id })
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Film>()
            .WithMany()
            .HasForeignKey(f => new { f.TenantId, f.FilmId })
            .HasPrincipalKey(f => new { f.TenantId, f.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(f => new { f.TenantId, f.LinkId, f.FilmId }).IsUnique();
        builder.HasIndex(f => new { f.TenantId, f.FilmId });
    }
}
