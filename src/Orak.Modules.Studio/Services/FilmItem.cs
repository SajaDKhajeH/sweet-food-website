using Orak.Modules.Studio.Domain;

namespace Orak.Modules.Studio.Services;

/// <summary>A film in the list of the CMS and in the choice for a link.</summary>
/// <param name="OfferingTitle">The service it is an example of.</param>
/// <param name="ViewCount">By customers with a link.</param>
public sealed record FilmItem(
    Guid Id,
    string Title,
    Guid? OfferingId,
    string? OfferingTitle,
    FilmSource Source,
    int? DurationSeconds,
    Guid? CoverMediaId,
    bool IsPublic,
    int LinkCount,
    int ViewCount);
