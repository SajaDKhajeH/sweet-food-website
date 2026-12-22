using Orak.SharedKernel.Publishing;

namespace Orak.Modules.Shop.Services;

/// <summary>A line of the page list.</summary>
public sealed record StorePageItem(Guid Id, string Title, string Slug, PublishStatus Status);
