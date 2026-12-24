using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Studio.Domain;
using Orak.Modules.Studio.Services;
using Orak.Persistence;

namespace Orak.Modules.Studio.Persistence;

internal sealed class TestimonialConfiguration : IEntityTypeConfiguration<Testimonial>
{
    public void Configure(EntityTypeBuilder<Testimonial> builder)
    {
        builder.ToTable("Testimonials", Schemas.Studio);
        builder.HasKey(t => t.Id);
        builder.Ignore(t => t.Label);

        builder.Property(t => t.Author).HasMaxLength(StudioText.TitleMaxLength).IsRequired();
        builder.Property(t => t.Occasion).HasMaxLength(StudioText.TitleMaxLength);
        builder.Property(t => t.Body).HasMaxLength(StudioText.LongTextMaxLength).IsRequired();

        builder.HasIndex(t => new { t.TenantId, t.SortOrder });
    }
}
