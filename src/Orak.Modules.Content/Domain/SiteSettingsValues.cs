namespace Orak.Modules.Content.Domain;

/// <summary>Validated and normalized values; only <see cref="Services.SiteSettingsValidator"/> makes them from input.</summary>
internal sealed record SiteSettingsValues(
    string BusinessName,
    string? Tagline,
    string? Phone,
    string? Mobile,
    string? Email,
    string? Address,
    string SocialLinksJson,
    string? DefaultSeoTitle,
    string? DefaultSeoDescription,
    string ThemeTokensJson,
    string? NotificationEmail,
    string? NotificationMobile,
    Guid? LogoMediaId = null,
    string? NotificationMobile2 = null,
    string? NotificationMobile3 = null);
