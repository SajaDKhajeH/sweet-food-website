using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orak.Modules.Content.Domain;
using Orak.Modules.Content.Services;
using Orak.Persistence;

namespace Orak.Modules.Content.Persistence;

internal sealed class SiteSettingsConfiguration : IEntityTypeConfiguration<SiteSettings>
{
    public void Configure(EntityTypeBuilder<SiteSettings> builder)
    {
        builder.ToTable("SiteSettings", Schemas.Content, table =>
        {
            table.HasCheckConstraint("CK_SiteSettings_SocialLinksJson", "ISJSON([SocialLinksJson]) = 1");
            table.HasCheckConstraint("CK_SiteSettings_ThemeTokensJson", "ISJSON([ThemeTokensJson]) = 1");
        });
        builder.HasKey(s => s.Id);

        builder.Property(s => s.BusinessName).HasMaxLength(SiteSettingsInput.NameMaxLength).IsRequired();
        builder.Property(s => s.Tagline).HasMaxLength(SiteSettingsInput.NameMaxLength);
        builder.Property(s => s.Phone).HasMaxLength(SiteSettingsInput.PhoneMaxLength);
        builder.Property(s => s.Mobile).HasMaxLength(11);
        builder.Property(s => s.Email).HasMaxLength(SiteSettingsInput.EmailMaxLength);
        builder.Property(s => s.Address).HasMaxLength(SiteSettingsInput.TextMaxLength);
        builder.Property(s => s.SocialLinksJson).IsRequired();
        builder.Property(s => s.DefaultSeoTitle).HasMaxLength(SiteSettingsInput.NameMaxLength);
        builder.Property(s => s.DefaultSeoDescription).HasMaxLength(SiteSettingsInput.TextMaxLength);
        builder.Property(s => s.ThemeTokensJson).IsRequired();
        builder.Property(s => s.NotificationEmail).HasMaxLength(SiteSettingsInput.EmailMaxLength);
        builder.Property(s => s.NotificationMobile).HasMaxLength(11);
        builder.Property(s => s.NotificationMobile2).HasMaxLength(11);
        builder.Property(s => s.NotificationMobile3).HasMaxLength(11);
        builder.Property(s => s.AnnouncementText).HasMaxLength(AnnouncementInput.TextMaxLength);
        builder.Property(s => s.AnnouncementLink).HasMaxLength(AnnouncementInput.LinkMaxLength);
        builder.Property(s => s.RowVersion).IsRowVersion();

        builder.HasIndex(s => s.TenantId).IsUnique();
    }
}
