namespace Orak.Modules.Studio.Services;

/// <summary>The form of the settings of a studio.</summary>
public sealed class StudioSettingsInput
{
    public const int FigureCount = 4;
    public const int MaxLinkDays = 90;

    public string? HeroTitle { get; set; }

    public string? HeroText { get; set; }

    public Guid? HeroMediaId { get; set; }

    /// <summary>One that is public.</summary>
    public Guid? ShowreelFilmId { get; set; }

    /// <summary>Unsafe until the service has sanitized it.</summary>
    public string? AboutHtml { get; set; }

    public Guid? AboutMediaId { get; set; }

    /// <summary>Always <see cref="FigureCount"/>; empty ones are left out.</summary>
    public IReadOnlyList<StudioFigureInput> Figures { get; set; } = [.. Enumerable.Range(0, FigureCount).Select(_ => new StudioFigureInput())];

    /// <summary>Counts only without <see cref="IsBookingFromSystem"/>.</summary>
    public string? BookingAddress { get; set; }

    /// <summary>The automation system says where appointments are booked.</summary>
    public bool IsBookingFromSystem { get; set; }

    /// <summary>What it says; null when nothing can be booked there. Not saved from here.</summary>
    public string? SystemBookingAddress { get; set; }

    /// <summary>As typed.</summary>
    public string? LinkDays { get; set; }

    public bool ShowsViewingCode { get; set; }

    /// <summary>Whether this server allows <see cref="ShowsViewingCode"/>.</summary>
    public bool CanShowViewingCode { get; set; }

    public bool SendsToAutomation { get; set; }

    /// <summary>Whether this server knows where the automation system is.</summary>
    public bool CanSendToAutomation { get; set; }

    /// <summary>A new one; empty keeps the old one.</summary>
    public string? AutomationKey { get; set; }

    public bool HasAutomationKey { get; set; }

    public bool RemoveAutomationKey { get; set; }

    /// <summary>What was read, to notice when somebody else saved in the meantime.</summary>
    public byte[]? Version { get; set; }
}
