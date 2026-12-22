using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Orak.Persistence.Caching;

internal sealed class CacheInvalidationConfiguration : IEntityTypeConfiguration<CacheInvalidation>
{
    public void Configure(EntityTypeBuilder<CacheInvalidation> builder)
    {
        builder.ToTable("CacheInvalidations", Schemas.Platform);
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Tag).HasMaxLength(CacheInvalidation.TagMaxLength).IsRequired();

        builder.HasIndex(c => new { c.TenantId, c.Id });

        // For the cleanup, which goes through all tenants at once.
        builder.HasIndex(c => c.CreatedAt);
    }
}
