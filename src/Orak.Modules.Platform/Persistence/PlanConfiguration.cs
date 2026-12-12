using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;

namespace Orak.Modules.Platform.Persistence;

internal sealed class PlanConfiguration : IEntityTypeConfiguration<Plan>
{
    public void Configure(EntityTypeBuilder<Plan> builder)
    {
        builder.ToTable("Plans", Schemas.Platform, table =>
            table.HasCheckConstraint("CK_Plans_LimitsJson", "ISJSON([LimitsJson]) = 1"));
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Code).HasMaxLength(Plan.CodeMaxLength).IsRequired();
        builder.Property(p => p.Name).HasMaxLength(Plan.NameMaxLength).IsRequired();
        builder.Property(p => p.LimitsJson).IsRequired();

        builder.HasIndex(p => p.Code).IsUnique();
    }
}
