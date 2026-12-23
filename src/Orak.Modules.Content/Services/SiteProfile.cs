using Orak.Modules.Media.Services;

namespace Orak.Modules.Content.Services;

/// <summary>What the public site shows of the site settings.</summary>
/// <param name="PrimaryColor"><c>#rrggbb</c>, or null for the theme's own colour.</param>
public sealed record SiteProfile(
    string BusinessName,
    string? Tagline = null,
    string? Phone = null,
    string? Mobile = null,
    string? Email = null,
    string? Address = null,
    IReadOnlyList<SocialLink>? SocialLinks = null,
    string? PrimaryColor = null,
    MediaImage? Logo = null,
    string? DefaultSeoTitle = null,
    string? DefaultSeoDescription = null,
    Announcement? Announcement = null);
