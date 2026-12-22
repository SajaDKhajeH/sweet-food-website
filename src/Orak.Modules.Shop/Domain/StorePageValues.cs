using Orak.SharedKernel.Publishing;

namespace Orak.Modules.Shop.Domain;

/// <summary>Validated and normalized; only <see cref="Services.StorePageValidator"/> makes them from input.</summary>
internal sealed record StorePageValues(
    string Title,
    string Slug,
    string? BodyHtml,
    bool ShowInFooter,
    PublishStatus Status,
    string? SeoTitle,
    string? SeoDescription);
