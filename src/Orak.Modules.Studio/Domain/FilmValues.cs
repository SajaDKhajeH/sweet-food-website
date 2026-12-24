namespace Orak.Modules.Studio.Domain;

/// <summary>Validated and normalized: either the file or the address is there.</summary>
internal sealed record FilmValues(
    string Title,
    string? Description,
    Guid? OfferingId,
    FilmSource Source,
    Guid? FileId,
    long? FileBytes,
    string? EmbedAddress,
    int? DurationSeconds,
    Guid? CoverMediaId,
    bool IsPublic);
