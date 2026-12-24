using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Studio.Domain;

/// <summary>A work that every visitor may see: pictures and, if wanted, a public film (STUDIO.md §3).</summary>
internal sealed class PortfolioItem : Entity, ITenantOwned, IPublished
{
    private readonly List<PortfolioImage> _images = [];

    public Guid TenantId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Slug { get; private set; } = string.Empty;

    public Guid? OfferingId { get; private set; }

    public string? Summary { get; private set; }

    /// <summary>Sanitized.</summary>
    public string? BodyHtml { get; private set; }

    /// <summary>Where it was made.</summary>
    public string? Place { get; private set; }

    /// <summary>When, as the studio wants to say it.</summary>
    public string? DateText { get; private set; }

    /// <summary>A film that is public.</summary>
    public Guid? FilmId { get; private set; }

    /// <summary>On the home page.</summary>
    public bool IsFeatured { get; private set; }

    public int SortOrder { get; private set; }

    public PublishStatus Status { get; private set; }

    public string? SeoTitle { get; private set; }

    public string? SeoDescription { get; private set; }

    public string Label => Title;

    public IReadOnlyCollection<PortfolioImage> Images => _images;

    internal void Apply(PortfolioItemValues values)
    {
        Title = values.Title;
        Slug = values.Slug;
        OfferingId = values.OfferingId;
        Summary = values.Summary;
        BodyHtml = values.BodyHtml;
        Place = values.Place;
        DateText = values.DateText;
        FilmId = values.FilmId;
        IsFeatured = values.IsFeatured;
        Status = values.Status;
        SeoTitle = values.SeoTitle;
        SeoDescription = values.SeoDescription;

        if (!_images.OrderBy(i => i.SortOrder).Select(i => i.MediaAssetId).SequenceEqual(values.ImageIds))
        {
            _images.Clear();
            _images.AddRange(values.ImageIds.Select((image, index) => PortfolioImage.At(index, image)));
        }
    }

    public void PlaceAt(int sortOrder) => SortOrder = sortOrder;
}
