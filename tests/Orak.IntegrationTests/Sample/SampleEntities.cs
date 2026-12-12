using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.IntegrationTests.Sample;

// Test-only entities that prove the tenancy conventions before real tenant-owned entities exist.
// (Kept together on purpose: they are one fixture.)
public sealed class SampleNote : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }

    public required string Title { get; set; }

    public ICollection<SampleNoteLine> Lines { get; } = [];
}

public sealed class SampleNoteLine : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }

    public Guid NoteId { get; set; }

    public required string Text { get; set; }
}

public sealed class SamplePlatformRecord : Entity, IPlatformOwned
{
    public required string Name { get; set; }
}

internal sealed class SampleNoteConfiguration : IEntityTypeConfiguration<SampleNote>
{
    public void Configure(EntityTypeBuilder<SampleNote> builder)
    {
        builder.ToTable("Notes", "sample");
        builder.Property(n => n.Title).HasMaxLength(200);
        builder.HasAlternateKey(n => new { n.TenantId, n.Id });
        builder.HasIndex(n => new { n.TenantId, n.Title });
    }
}

internal sealed class SampleNoteLineConfiguration : IEntityTypeConfiguration<SampleNoteLine>
{
    public void Configure(EntityTypeBuilder<SampleNoteLine> builder)
    {
        builder.ToTable("NoteLines", "sample");
        builder.Property(l => l.Text).HasMaxLength(500);
        builder.HasIndex(l => new { l.TenantId, l.NoteId });
        builder.HasOne<SampleNote>()
            .WithMany(n => n.Lines)
            .HasForeignKey(l => new { l.TenantId, l.NoteId })
            .HasPrincipalKey(n => new { n.TenantId, n.Id })
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class SamplePlatformRecordConfiguration : IEntityTypeConfiguration<SamplePlatformRecord>
{
    public void Configure(EntityTypeBuilder<SamplePlatformRecord> builder) =>
        builder.ToTable("PlatformRecords", "sample");
}
