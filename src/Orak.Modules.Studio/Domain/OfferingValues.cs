using Orak.SharedKernel.Publishing;

namespace Orak.Modules.Studio.Domain;

/// <summary>Validated and normalized.</summary>
internal sealed record OfferingValues(
    string Title,
    string Slug,
    string? Summary,
    string? BodyHtml,
    string? PriceText,
    Guid? CoverMediaId,
    PublishStatus Status,
    string? SeoTitle,
    string? SeoDescription);
