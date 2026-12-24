using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Studio.Domain;
using Orak.Modules.Studio.Services;
using Orak.Persistence;

namespace Orak.Modules.Studio.Persistence;

internal sealed class TeamMemberConfiguration : IEntityTypeConfiguration<TeamMember>
{
    public void Configure(EntityTypeBuilder<TeamMember> builder)
    {
        builder.ToTable("TeamMembers", Schemas.Studio);
        builder.HasKey(m => m.Id);
        builder.Ignore(m => m.Label);

        builder.Property(m => m.Name).HasMaxLength(StudioText.TitleMaxLength).IsRequired();
        builder.Property(m => m.Role).HasMaxLength(StudioText.TitleMaxLength);

        builder.HasIndex(m => new { m.TenantId, m.SortOrder });
    }
}
