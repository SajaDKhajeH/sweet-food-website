using Orak.SharedKernel.Publishing;

namespace Orak.Modules.Shop.Services;

/// <summary>The category form: stored values on the way out, whatever was typed on the way in.</summary>
public sealed class ShopCategoryInput
{
    public const int NameMaxLength = CatalogFields.NameMaxLength;
    public const int TextMaxLength = CatalogFields.TextMaxLength;

    public string? Name { get; set; }

    /// <summary>Empty means: made from the name.</summary>
    public string? Slug { get; set; }

    /// <summary>Unsafe until the service has sanitized it.</summary>
    public string? DescriptionHtml { get; set; }

    public Guid? ImageMediaId { get; set; }

    public PublishStatus Status { get; set; } = PublishStatus.Draft;

    public string? SeoTitle { get; set; }

    public string? SeoDescription { get; set; }
}
