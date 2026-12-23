using Orak.SharedKernel.Results;

namespace Orak.Modules.Content.Domain;

internal static class ContentErrors
{
    public static readonly Error BusinessNameRequired =
        new Error("content.site_settings.business_name_required", "Content.SiteSettings.BusinessNameRequired");

    public static readonly Error TextTooLong =
        new Error("content.site_settings.text_too_long", "Content.SiteSettings.TextTooLong");

    public static readonly Error PhoneInvalid =
        new Error("content.site_settings.phone_invalid", "Content.SiteSettings.PhoneInvalid");

    public static readonly Error MobileInvalid =
        new Error("content.site_settings.mobile_invalid", "Content.SiteSettings.MobileInvalid");

    public static readonly Error EmailInvalid =
        new Error("content.site_settings.email_invalid", "Content.SiteSettings.EmailInvalid");

    public static readonly Error SocialLinkInvalid =
        new Error("content.site_settings.social_link_invalid", "Content.SiteSettings.SocialLinkInvalid");

    public static readonly Error ColorInvalid =
        new Error("content.site_settings.color_invalid", "Content.SiteSettings.ColorInvalid");

    public static readonly Error ColorUnreadable =
        new Error("content.site_settings.color_unreadable", "Content.SiteSettings.ColorUnreadable");

    public static readonly Error LogoNotFound =
        new Error("content.site_settings.logo_not_found", "Content.SiteSettings.LogoNotFound");

    public static readonly Error SocialIconNotFound =
        new Error("content.site_settings.social_icon_not_found", "Content.SiteSettings.SocialIconNotFound");

    public static readonly Error AnnouncementLinkInvalid =
        new Error("content.announcement.link_invalid", "Content.Announcement.LinkInvalid");

    public static readonly Error AnnouncementLinkAlone =
        new Error("content.announcement.link_alone", "Content.Announcement.LinkAlone");

    public static readonly Error AnnouncementEndInvalid =
        new Error("content.announcement.end_invalid", "Content.Announcement.EndInvalid");

    public static readonly Error SiteSettingsConflict =
        new Error("content.site_settings.conflict", "Content.SiteSettings.Conflict");
}
