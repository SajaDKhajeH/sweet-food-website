using Orak.SharedKernel.Publishing;

namespace Orak.Modules.Studio.Services;

/// <summary>The form of a work: stored values on the way out, whatever was typed on the way in.</summary>
public sealed class PortfolioItemInput
{
    public const int MaxImages = 60;

    public string? Title { get; set; }

    /// <summary>Empty means: made from the title.</summary>
    public string? Slug { get; set; }

    public Guid? OfferingId { get; set; }

    public string? Summary { get; set; }

    /// <summary>Unsafe until the service has sanitized it.</summary>
    public string? BodyHtml { get; set; }

    public string? Place { get; set; }

    public string? DateText { get; set; }

    /// <summary>One that is public.</summary>
    public Guid? FilmId { get; set; }

    public bool IsFeatured { get; set; }

    /// <summary>The first one is the cover.</summary>
    public IReadOnlyList<Guid> ImageIds { get; set; } = [];

    public PublishStatus Status { get; set; } = PublishStatus.Draft;

    public string? SeoTitle { get; set; }

    public string? SeoDescription { get; set; }
}
