using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Studio.Domain;
using Orak.Modules.Studio.Services;
using Orak.Persistence;

namespace Orak.Modules.Studio.Persistence;

internal sealed class StudioRequestEventConfiguration : IEntityTypeConfiguration<StudioRequestEvent>
{
    public void Configure(EntityTypeBuilder<StudioRequestEvent> builder)
    {
        builder.ToTable("StudioRequestEvents", Schemas.Studio, table =>
            table.HasCheckConstraint("CK_StudioRequestEvents_Kind", "[Kind] BETWEEN 1 AND 9"));
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Note).HasMaxLength(StudioText.LongTextMaxLength);

        builder.HasOne<StudioRequest>()
            .WithMany()
            .HasForeignKey(e => new { e.TenantId, e.RequestId })
            .HasPrincipalKey(r => new { r.TenantId, r.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(e => new { e.TenantId, e.RequestId });
    }
}
