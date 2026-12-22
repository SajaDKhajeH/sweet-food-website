using Orak.SharedKernel.Publishing;

namespace Orak.Modules.Shop.Services;

/// <summary>The page form: stored values on the way out, whatever was typed on the way in.</summary>
public sealed class StorePageInput
{
    public const int TitleMaxLength = CatalogFields.NameMaxLength;
    public const int TextMaxLength = CatalogFields.TextMaxLength;

    public string? Title { get; set; }

    /// <summary>Empty means: made from the title.</summary>
    public string? Slug { get; set; }

    /// <summary>Unsafe until the service has sanitized it.</summary>
    public string? BodyHtml { get; set; }

    public bool ShowInFooter { get; set; } = true;

    public PublishStatus Status { get; set; } = PublishStatus.Draft;

    public string? SeoTitle { get; set; }

    public string? SeoDescription { get; set; }
}
