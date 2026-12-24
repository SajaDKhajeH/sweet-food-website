using Orak.SharedKernel.Publishing;

namespace Orak.Modules.Studio.Domain;

/// <summary>Validated and normalized.</summary>
internal sealed record PortfolioItemValues(
    string Title,
    string Slug,
    Guid? OfferingId,
    string? Summary,
    string? BodyHtml,
    string? Place,
    string? DateText,
    Guid? FilmId,
    bool IsFeatured,
    IReadOnlyList<Guid> ImageIds,
    PublishStatus Status,
    string? SeoTitle,
    string? SeoDescription);
