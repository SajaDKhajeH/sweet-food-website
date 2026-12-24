using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;

namespace Orak.Modules.Shop.Persistence;

internal sealed class SizeChartConfiguration : IEntityTypeConfiguration<SizeChart>
{
    public void Configure(EntityTypeBuilder<SizeChart> builder)
    {
        builder.ToTable("SizeCharts", Schemas.Shop, table =>
        {
            table.HasCheckConstraint("CK_SizeCharts_Kind", "[Kind] IN (1, 2)");
            table.HasCheckConstraint("CK_SizeCharts_RowsJson", "ISJSON([RowsJson]) = 1");
        });
        builder.HasKey(c => c.Id);
        builder.HasAlternateKey(c => new { c.TenantId, c.Id });

        builder.Property(c => c.Name).HasMaxLength(SizeChartInput.NameMaxLength).IsRequired();
        builder.Property(c => c.Note).HasMaxLength(CatalogFields.TextMaxLength);
        builder.Property(c => c.RowsJson).HasMaxLength(4000).IsRequired();
        builder.Property(c => c.RowVersion).IsRowVersion();

        builder.HasIndex(c => new { c.TenantId, c.Name }).IsUnique();
    }
}
