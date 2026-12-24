using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Studio.Domain;
using Orak.Modules.Studio.Services;
using Orak.Persistence;

namespace Orak.Modules.Studio.Persistence;

internal sealed class ViewingLinkConfiguration : IEntityTypeConfiguration<ViewingLink>
{
    public void Configure(EntityTypeBuilder<ViewingLink> builder)
    {
        builder.ToTable("ViewingLinks", Schemas.Studio);
        builder.HasKey(l => l.Id);
        builder.HasAlternateKey(l => new { l.TenantId, l.Id });

        builder.Property(l => l.Token).HasMaxLength(ViewingLink.TokenLength).IsUnicode(false).IsRequired();
        builder.Property(l => l.Mobile).HasMaxLength(11).IsRequired();
        builder.Property(l => l.Message).HasMaxLength(StudioText.TextMaxLength);

        builder.HasOne<StudioRequest>()
            .WithMany()
            .HasForeignKey(l => new { l.TenantId, l.RequestId })
            .HasPrincipalKey(r => new { r.TenantId, r.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(l => new { l.TenantId, l.Token }).IsUnique();
        builder.HasIndex(l => new { l.TenantId, l.RequestId });
    }
}
