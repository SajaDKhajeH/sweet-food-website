using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

internal sealed class ShopCategory : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Unique within the tenant; part of the public address.</summary>
    public string Slug { get; private set; } = string.Empty;

    /// <summary>Sanitized.</summary>
    public string? DescriptionHtml { get; private set; }

    /// <summary>An image of the media module.</summary>
    public Guid? ImageMediaId { get; private set; }

    public int SortOrder { get; private set; }

    public PublishStatus Status { get; private set; }

    public string? SeoTitle { get; private set; }

    public string? SeoDescription { get; private set; }

    internal void Apply(ShopCategoryValues values)
    {
        Name = values.Name;
        Slug = values.Slug;
        DescriptionHtml = values.DescriptionHtml;
        ImageMediaId = values.ImageMediaId;
        Status = values.Status;
        SeoTitle = values.SeoTitle;
        SeoDescription = values.SeoDescription;
    }

    internal void PlaceAt(int sortOrder) => SortOrder = sortOrder;
}
