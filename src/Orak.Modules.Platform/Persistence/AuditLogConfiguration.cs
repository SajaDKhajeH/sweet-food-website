using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;

namespace Orak.Modules.Platform.Persistence;

// No foreign keys: an entry outlives whatever it refers to.
internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs", Schemas.Platform, table =>
            table.HasCheckConstraint("CK_AuditLogs_DetailsJson", "ISJSON([DetailsJson]) = 1"));
        builder.HasKey(a => a.Id);

        builder.Property(a => a.Action).HasMaxLength(AuditLog.ActionMaxLength).IsRequired();
        builder.Property(a => a.EntityType).HasMaxLength(AuditLog.EntityTypeMaxLength).IsRequired();
        builder.Property(a => a.DetailsJson).IsRequired();
        builder.Property(a => a.IpHash).HasMaxLength(AuditLog.IpHashMaxLength);

        builder.HasIndex(a => new { a.TenantId, a.At }).IsDescending(false, true);
        builder.HasIndex(a => a.At).IsDescending(true);
        builder.HasIndex(a => new { a.ActorUserId, a.At }).IsDescending(false, true);
    }
}
