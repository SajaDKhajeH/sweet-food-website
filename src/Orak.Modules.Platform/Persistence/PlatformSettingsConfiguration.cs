using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Platform.Domain;
using Orak.Persistence;

namespace Orak.Modules.Platform.Persistence;

internal sealed class PlatformSettingsConfiguration : IEntityTypeConfiguration<PlatformSettings>
{
    public void Configure(EntityTypeBuilder<PlatformSettings> builder)
    {
        builder.ToTable("PlatformSettings", Schemas.Platform, table =>
            table.HasCheckConstraint("CK_PlatformSettings_SingletonKey", $"[SingletonKey] = {PlatformSettings.TheOnlyKey}"));
        builder.HasKey(s => s.Id);

        builder.Property(s => s.FooterCreditText).HasMaxLength(PlatformSettings.FooterCreditTextMaxLength).IsRequired();
        builder.Property(s => s.FooterCreditLink).HasMaxLength(PlatformSettings.FooterCreditLinkMaxLength);
        builder.Property(s => s.SupportPhone).HasMaxLength(PlatformSettings.SupportPhoneMaxLength).IsUnicode(false);
        builder.Property(s => s.SupportLink).HasMaxLength(PlatformSettings.SupportLinkMaxLength);
        builder.Property(s => s.RowVersion).IsRowVersion();

        builder.HasIndex(s => s.SingletonKey).IsUnique();
    }
}
