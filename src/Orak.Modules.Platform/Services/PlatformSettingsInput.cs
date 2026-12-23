using Orak.Modules.Platform.Domain;

namespace Orak.Modules.Platform.Services;

/// <summary>The form of the settings of the platform, as typed.</summary>
public sealed class PlatformSettingsInput
{
    public const int FooterCreditTextMaxLength = PlatformSettings.FooterCreditTextMaxLength;
    public const int FooterCreditLinkMaxLength = PlatformSettings.FooterCreditLinkMaxLength;
    public const int SupportLinkMaxLength = PlatformSettings.SupportLinkMaxLength;

    public string? FooterCreditText { get; set; }

    /// <summary>An https address; empty for a line that leads nowhere.</summary>
    public string? FooterCreditLink { get; set; }

    /// <summary>A mobile or a landline with its code; empty for none.</summary>
    public string? SupportPhone { get; set; }

    /// <summary>An https address in a messenger; empty for none.</summary>
    public string? SupportLink { get; set; }

    /// <summary>The state this form was filled from; null if nothing was stored yet.</summary>
    public byte[]? Version { get; init; }
}
