namespace Orak.Modules.Content.Services;

/// <summary>The settings form: stored values on the way out, whatever the owner typed on the way in.</summary>
public sealed class SiteSettingsInput
{
    public const int NameMaxLength = 200;
    public const int TextMaxLength = 500;
    public const int EmailMaxLength = 256;
    public const int PhoneMaxLength = 20;

    public string? BusinessName { get; set; }

    public string? Tagline { get; set; }

    /// <summary>An image uploaded through the media module.</summary>
    public Guid? LogoMediaId { get; set; }

    public string? Phone { get; set; }

    public string? Mobile { get; set; }

    public string? Email { get; set; }

    public string? Address { get; set; }

    /// <summary>A handle or an address per network; a missing or empty one means no link.</summary>
    public Dictionary<SocialNetwork, string?> SocialLinks { get; init; } = [];

    /// <summary>
    /// Images uploaded through the media module, in place of the logos of the networks. One for a network without a link
    /// is not stored.
    /// </summary>
    public Dictionary<SocialNetwork, Guid?> SocialIcons { get; init; } = [];

    public string? DefaultSeoTitle { get; set; }

    public string? DefaultSeoDescription { get; set; }

    /// <summary><c>#rrggbb</c>; empty means the theme's own colour.</summary>
    public string? PrimaryColor { get; set; }

    public string? NotificationEmail { get; set; }

    public string? NotificationMobile { get; set; }

    public string? NotificationMobile2 { get; set; }

    public string? NotificationMobile3 { get; set; }

    /// <summary>The state this form was filled from; null if nothing was stored yet.</summary>
    public byte[]? Version { get; init; }
}
