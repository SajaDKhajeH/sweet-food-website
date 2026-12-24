using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class SewingStepConfiguration : IEntityTypeConfiguration<SewingStep>
{
    public void Configure(EntityTypeBuilder<SewingStep> builder)
    {
        builder.ToTable(
            "SewingSteps", Schemas.Shop, table => table.HasCheckConstraint("CK_SewingSteps_Stage", "[Stage] BETWEEN 1 AND 4"));
        builder.HasKey(s => s.Id);
        builder.HasAlternateKey(s => new { s.TenantId, s.Id });

        builder.Property(s => s.Note).HasMaxLength(SewingStepInput.NoteMaxLength);
        builder.Property(s => s.RowVersion).IsRowVersion();

        builder.HasOne<OrderLine>()
            .WithMany()
            .HasForeignKey(s => new { s.TenantId, s.OrderLineId })
            .HasPrincipalKey(l => new { l.TenantId, l.Id })
            .OnDelete(DeleteBehavior.Cascade);

        // A garment reaches a stage once.
        builder.HasIndex(s => new { s.TenantId, s.OrderLineId, s.Stage }).IsUnique();
    }
}
