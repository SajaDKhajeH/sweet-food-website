using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Studio.Domain;

/// <summary>The settings only a studio has. One row per tenant, created with it.</summary>
internal sealed class StudioSettings : Entity, ITenantOwned
{
    public const int DefaultLinkDays = 7;

    public Guid TenantId { get; private set; }

    public string? HeroTitle { get; private set; }

    public string? HeroText { get; private set; }

    /// <summary>An image of the media module.</summary>
    public Guid? HeroMediaId { get; private set; }

    /// <summary>A public film for the home page.</summary>
    public Guid? ShowreelFilmId { get; private set; }

    /// <summary>Sanitized.</summary>
    public string? AboutHtml { get; private set; }

    /// <summary>An image of the media module.</summary>
    public Guid? AboutMediaId { get; private set; }

    /// <summary>Such as years of work: up to four pairs of a number and a label, as JSON.</summary>
    public string FiguresJson { get; private set; } = "[]";

    /// <summary>Where appointments are booked, on another site.</summary>
    public string? BookingAddress { get; private set; }

    /// <summary>How long a new viewing link works unless the staff says otherwise.</summary>
    public int LinkDays { get; private set; } = DefaultLinkDays;

    /// <summary>
    /// The code of a viewing link stands on the page instead of being sent. Counts only where
    /// <see cref="Services.ViewingCodeDelivery.CanBeShown"/> says so.
    /// </summary>
    public bool ShowsViewingCode { get; private set; }

    /// <summary>New requests go to the automation system as well.</summary>
    public bool SendsToAutomation { get; private set; }

    /// <summary>What the automation system knows the studio by, encrypted; never shown again after it was entered.</summary>
    public string? AutomationKeyProtected { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    /// <summary>Everything except the key.</summary>
    internal void Apply(StudioSettingsValues values)
    {
        HeroTitle = values.HeroTitle;
        HeroText = values.HeroText;
        HeroMediaId = values.HeroMediaId;
        ShowreelFilmId = values.ShowreelFilmId;
        AboutHtml = values.AboutHtml;
        AboutMediaId = values.AboutMediaId;
        FiguresJson = values.FiguresJson;
        BookingAddress = values.BookingAddress;
        LinkDays = values.LinkDays;
        ShowsViewingCode = values.ShowsViewingCode;
        SendsToAutomation = values.SendsToAutomation;
    }

    internal void SetAutomationKey(string? encrypted) => AutomationKeyProtected = encrypted;
}
