using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Studio.Domain;
using Orak.Modules.Studio.Services;
using Orak.Persistence;

namespace Orak.Modules.Studio.Persistence;

internal sealed class FilmConfiguration : IEntityTypeConfiguration<Film>
{
    public void Configure(EntityTypeBuilder<Film> builder)
    {
        builder.ToTable("Films", Schemas.Studio, table =>
            table.HasCheckConstraint(
                "CK_Films_Source",
                "([Source] = 1 AND [FileId] IS NOT NULL AND [EmbedAddress] IS NULL) OR ([Source] = 2 AND [FileId] IS NULL AND [EmbedAddress] IS NOT NULL)"));
        builder.HasKey(f => f.Id);
        builder.HasAlternateKey(f => new { f.TenantId, f.Id });
        builder.Ignore(f => f.Label);

        builder.Property(f => f.Title).HasMaxLength(StudioText.TitleMaxLength).IsRequired();
        builder.Property(f => f.Description).HasMaxLength(StudioText.TextMaxLength);
        builder.Property(f => f.EmbedAddress).HasMaxLength(StudioText.AddressMaxLength);

        builder.HasOne<Offering>()
            .WithMany()
            .HasForeignKey(f => new { f.TenantId, f.OfferingId })
            .HasPrincipalKey(o => new { o.TenantId, o.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(f => new { f.TenantId, f.SortOrder });
        builder.HasIndex(f => new { f.TenantId, f.OfferingId });
        builder.HasIndex(f => new { f.TenantId, f.FileId }).IsUnique().HasFilter("[FileId] IS NOT NULL");
    }
}
