namespace Orak.Modules.Studio.Domain;

/// <summary>Validated and normalized.</summary>
internal sealed record StudioSettingsValues(
    string? HeroTitle,
    string? HeroText,
    Guid? HeroMediaId,
    Guid? ShowreelFilmId,
    string? AboutHtml,
    Guid? AboutMediaId,
    string FiguresJson,
    string? BookingAddress,
    int LinkDays,
    bool ShowsViewingCode,
    bool SendsToAutomation,
    string? AutomationKey);
