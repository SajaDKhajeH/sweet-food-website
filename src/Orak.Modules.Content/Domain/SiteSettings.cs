using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Content.Domain;

/// <summary>What the owner says about the business on every page of the site. One row per tenant.</summary>
internal sealed class SiteSettings : Entity, ITenantOwned
{
    internal const string EmptyJson = "{}";

    private SiteSettings()
    {
    }

    public Guid TenantId { get; private set; }

    public string BusinessName { get; private set; } = string.Empty;

    public string? Tagline { get; private set; }

    /// <summary>An image of the media module.</summary>
    public Guid? LogoMediaId { get; private set; }

    public string? Phone { get; private set; }

    public string? Mobile { get; private set; }

    public string? Email { get; private set; }

    public string? Address { get; private set; }

    /// <summary>
    /// Canonical URLs by <see cref="Services.SocialNetwork"/> name, and beside them, as "{name}Icon", the ids of the
    /// owner's own icons.
    /// </summary>
    public string SocialLinksJson { get; private set; } = EmptyJson;

    public string? DefaultSeoTitle { get; private set; }

    public string? DefaultSeoDescription { get; private set; }

    /// <summary>Only the tokens that differ from the theme's own values.</summary>
    public string ThemeTokensJson { get; private set; } = EmptyJson;

    public string? NotificationEmail { get; private set; }

    public string? NotificationMobile { get; private set; }

    /// <summary>Another number that gets the same messages.</summary>
    public string? NotificationMobile2 { get; private set; }

    /// <summary>Another number that gets the same messages.</summary>
    public string? NotificationMobile3 { get; private set; }

    /// <summary>A line above every page of the site; null when there is none.</summary>
    public string? AnnouncementText { get; private set; }

    /// <summary>Where it leads: a path of the site or an https address.</summary>
    public string? AnnouncementLink { get; private set; }

    /// <summary>From then on it is not shown any more.</summary>
    public DateTimeOffset? AnnouncementEndsAt { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    internal static SiteSettings Create(SiteSettingsValues values)
    {
        var settings = new SiteSettings();
        settings.Apply(values);
        return settings;
    }

    /// <summary>For a site whose settings nobody has saved yet.</summary>
    internal static SiteSettings Named(string businessName) => new() { BusinessName = businessName };

    internal void Apply(SiteSettingsValues values)
    {
        BusinessName = values.BusinessName;
        Tagline = values.Tagline;
        LogoMediaId = values.LogoMediaId;
        Phone = values.Phone;
        Mobile = values.Mobile;
        Email = values.Email;
        Address = values.Address;
        SocialLinksJson = values.SocialLinksJson;
        DefaultSeoTitle = values.DefaultSeoTitle;
        DefaultSeoDescription = values.DefaultSeoDescription;
        ThemeTokensJson = values.ThemeTokensJson;
        NotificationEmail = values.NotificationEmail;
        NotificationMobile = values.NotificationMobile;
        NotificationMobile2 = values.NotificationMobile2;
        NotificationMobile3 = values.NotificationMobile3;
    }

    /// <param name="text">Null for no announcement.</param>
    /// <param name="link">Null when it leads nowhere.</param>
    /// <param name="endsAt">Null when it stays until somebody removes it.</param>
    internal void Announce(string? text, string? link, DateTimeOffset? endsAt)
    {
        AnnouncementText = text;
        AnnouncementLink = text is null ? null : link;
        AnnouncementEndsAt = text is null ? null : endsAt;
    }
}
