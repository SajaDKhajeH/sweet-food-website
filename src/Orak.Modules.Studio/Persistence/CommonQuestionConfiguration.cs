using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Studio.Domain;
using Orak.Modules.Studio.Services;
using Orak.Persistence;

namespace Orak.Modules.Studio.Persistence;

internal sealed class CommonQuestionConfiguration : IEntityTypeConfiguration<CommonQuestion>
{
    public void Configure(EntityTypeBuilder<CommonQuestion> builder)
    {
        builder.ToTable("CommonQuestions", Schemas.Studio);
        builder.HasKey(q => q.Id);
        builder.Ignore(q => q.Label);

        builder.Property(q => q.Question).HasMaxLength(StudioText.TitleMaxLength).IsRequired();
        builder.Property(q => q.Answer).HasMaxLength(StudioText.LongTextMaxLength).IsRequired();

        builder.HasIndex(q => new { q.TenantId, q.SortOrder });
    }
}
