using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class LengthGuideConfiguration : IEntityTypeConfiguration<LengthGuide>
{
    public void Configure(EntityTypeBuilder<LengthGuide> builder)
    {
        builder.ToTable("LengthGuides", Schemas.Shop, table =>
            table.HasCheckConstraint("CK_LengthGuides_NumbersJson", "ISJSON([NumbersJson]) = 1"));
        builder.HasKey(g => g.Id);

        builder.Property(g => g.NumbersJson).HasMaxLength(4000).IsRequired();
        builder.Property(g => g.RowVersion).IsRowVersion();

        builder.HasIndex(g => g.TenantId).IsUnique();
    }
}
