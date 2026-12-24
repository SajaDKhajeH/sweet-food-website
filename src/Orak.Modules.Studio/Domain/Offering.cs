using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Studio.Domain;

/// <summary>Something the studio does, such as weddings or children (STUDIO.md §3).</summary>
internal sealed class Offering : Entity, ITenantOwned, IPublished
{
    public Guid TenantId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Slug { get; private set; } = string.Empty;

    /// <summary>For the cards.</summary>
    public string? Summary { get; private set; }

    /// <summary>Sanitized.</summary>
    public string? BodyHtml { get; private set; }

    /// <summary>Only a text, never calculated with (ADR-0008).</summary>
    public string? PriceText { get; private set; }

    /// <summary>An image of the media module.</summary>
    public Guid? CoverMediaId { get; private set; }

    public int SortOrder { get; private set; }

    public PublishStatus Status { get; private set; }

    public string? SeoTitle { get; private set; }

    public string? SeoDescription { get; private set; }

    public string Label => Title;

    internal void Apply(OfferingValues values)
    {
        Title = values.Title;
        Slug = values.Slug;
        Summary = values.Summary;
        BodyHtml = values.BodyHtml;
        PriceText = values.PriceText;
        CoverMediaId = values.CoverMediaId;
        Status = values.Status;
        SeoTitle = values.SeoTitle;
        SeoDescription = values.SeoDescription;
    }

    public void PlaceAt(int sortOrder) => SortOrder = sortOrder;
}
