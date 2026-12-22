using Orak.SharedKernel.Publishing;

namespace Orak.Modules.Shop.Domain;

/// <summary>Validated and normalized; only <see cref="Services.ShopCategoryValidator"/> makes them from input.</summary>
internal sealed record ShopCategoryValues(
    string Name,
    string Slug,
    string? DescriptionHtml,
    Guid? ImageMediaId,
    PublishStatus Status,
    string? SeoTitle,
    string? SeoDescription);
