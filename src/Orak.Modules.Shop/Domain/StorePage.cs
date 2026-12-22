using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>A simple text page such as "about us", until the block-based pages exist (DOMAIN-MODEL.md §3.8).</summary>
internal sealed class StorePage : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    /// <summary>Unique within the tenant; part of the public address.</summary>
    public string Slug { get; private set; } = string.Empty;

    /// <summary>Sanitized.</summary>
    public string? BodyHtml { get; private set; }

    public bool ShowInFooter { get; private set; }

    public int SortOrder { get; private set; }

    public PublishStatus Status { get; private set; }

    public string? SeoTitle { get; private set; }

    public string? SeoDescription { get; private set; }

    internal void Apply(StorePageValues values)
    {
        Title = values.Title;
        Slug = values.Slug;
        BodyHtml = values.BodyHtml;
        ShowInFooter = values.ShowInFooter;
        Status = values.Status;
        SeoTitle = values.SeoTitle;
        SeoDescription = values.SeoDescription;
    }

    internal void PlaceAt(int sortOrder) => SortOrder = sortOrder;
}
