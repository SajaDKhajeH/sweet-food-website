using Orak.SharedKernel.Publishing;

namespace Orak.Modules.Studio.Services;

/// <summary>The form of a service: stored values on the way out, whatever was typed on the way in.</summary>
public sealed class OfferingInput
{
    public string? Title { get; set; }

    /// <summary>Empty means: made from the title.</summary>
    public string? Slug { get; set; }

    public string? Summary { get; set; }

    /// <summary>Unsafe until the service has sanitized it.</summary>
    public string? BodyHtml { get; set; }

    public string? PriceText { get; set; }

    public Guid? CoverMediaId { get; set; }

    public PublishStatus Status { get; set; } = PublishStatus.Draft;

    public string? SeoTitle { get; set; }

    public string? SeoDescription { get; set; }
}
