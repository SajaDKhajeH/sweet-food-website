using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform.Domain;

/// <summary>What the SuperAdmin decides for all sites. At most one row; without one, everything has its default.</summary>
internal sealed class PlatformSettings : Entity, IPlatformOwned
{
    internal const int FooterCreditTextMaxLength = 80;
    internal const int FooterCreditLinkMaxLength = 300;
    internal const int SupportPhoneMaxLength = 11;
    internal const int SupportLinkMaxLength = 300;

    /// <summary>The same for every row, so that a second one breaks a unique index.</summary>
    internal const byte TheOnlyKey = 1;

    private PlatformSettings()
    {
    }

    public byte SingletonKey { get; private set; } = TheOnlyKey;

    /// <summary>The last line of every site.</summary>
    public string FooterCreditText { get; private set; } = string.Empty;

    /// <summary>Where that line leads: an https address, or null for nowhere.</summary>
    public string? FooterCreditLink { get; private set; }

    /// <summary>Digits only; the staff of every tenant sees it in the help. Null while there is none.</summary>
    public string? SupportPhone { get; private set; }

    /// <summary>An https address in a messenger, for the same purpose.</summary>
    public string? SupportLink { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    internal static PlatformSettings Create(string footerCreditText, string? footerCreditLink)
    {
        var settings = new PlatformSettings();
        settings.Credit(footerCreditText, footerCreditLink);
        return settings;
    }

    internal void Credit(string text, string? link)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        FooterCreditText = text;
        FooterCreditLink = link;
    }

    internal void Support(string? phone, string? link)
    {
        SupportPhone = phone;
        SupportLink = link;
    }
}
