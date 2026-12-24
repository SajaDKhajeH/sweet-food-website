using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Studio.Domain;
using Orak.Modules.Studio.Services;
using Orak.Persistence;

namespace Orak.Modules.Studio.Persistence;

internal sealed class StudioSettingsConfiguration : IEntityTypeConfiguration<StudioSettings>
{
    public void Configure(EntityTypeBuilder<StudioSettings> builder)
    {
        builder.ToTable("StudioSettings", Schemas.Studio, table =>
        {
            table.HasCheckConstraint("CK_StudioSettings_LinkDays", "[LinkDays] BETWEEN 1 AND 90");
            table.HasCheckConstraint("CK_StudioSettings_FiguresJson", "ISJSON([FiguresJson]) = 1");
        });
        builder.HasKey(s => s.Id);

        builder.Property(s => s.HeroTitle).HasMaxLength(StudioText.TitleMaxLength);
        builder.Property(s => s.HeroText).HasMaxLength(StudioText.TextMaxLength);
        builder.Property(s => s.FiguresJson).HasMaxLength(StudioText.LongTextMaxLength).IsRequired();
        builder.Property(s => s.BookingAddress).HasMaxLength(StudioText.AddressMaxLength);
        builder.Property(s => s.SystemBookingAddress).HasMaxLength(StudioText.AddressMaxLength);
        builder.Property(s => s.AutomationKeyProtected).HasMaxLength(2000);
        builder.Property(s => s.RowVersion).IsRowVersion();

        builder.HasOne<Film>()
            .WithMany()
            .HasForeignKey(s => new { s.TenantId, s.ShowreelFilmId })
            .HasPrincipalKey(f => new { f.TenantId, f.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(s => s.TenantId).IsUnique();
    }
}
