using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Forms.Domain;
using Orak.Persistence;

namespace Orak.Modules.Forms.Persistence;

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages", Schemas.Forms, table =>
        {
            table.HasCheckConstraint("CK_OutboxMessages_Channel", "[Channel] IN (1, 2)");
            table.HasCheckConstraint("CK_OutboxMessages_Status", "[Status] BETWEEN 1 AND 3");
        });
        builder.HasKey(m => m.Id);

        builder.Property(m => m.To).HasMaxLength(256).IsRequired();
        builder.Property(m => m.Subject).HasMaxLength(200).IsRequired();
        builder.Property(m => m.Body).IsRequired();

        // What was not delivered for one tenant.
        builder.HasIndex(m => new { m.TenantId, m.Status });

        builder.HasIndex(m => new { m.TenantId, m.RelatedEntityId }).HasFilter("[RelatedEntityId] IS NOT NULL");

        // For the dispatcher, which looks for work in all tenants at once.
        builder.HasIndex(m => new { m.Status, m.NextAttemptAt });
    }
}
