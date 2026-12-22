using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Content.Domain;
using Orak.Persistence;

namespace Orak.Modules.Content.Persistence;

internal sealed class RedirectConfiguration : IEntityTypeConfiguration<Redirect>
{
    public void Configure(EntityTypeBuilder<Redirect> builder)
    {
        builder.ToTable("Redirects", Schemas.Content, table =>
            table.HasCheckConstraint("CK_Redirects_StatusCode", "[StatusCode] IN (301, 302)"));
        builder.HasKey(r => r.Id);

        builder.Property(r => r.FromPath).HasMaxLength(Redirect.PathMaxLength).IsRequired();
        builder.Property(r => r.ToPath).HasMaxLength(Redirect.PathMaxLength).IsRequired();

        builder.HasIndex(r => new { r.TenantId, r.FromPath }).IsUnique();
    }
}
