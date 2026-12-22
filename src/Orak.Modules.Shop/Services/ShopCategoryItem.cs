using Orak.SharedKernel.Publishing;

namespace Orak.Modules.Shop.Services;

/// <summary>A line of the category list.</summary>
public sealed record ShopCategoryItem(Guid Id, string Name, string Slug, PublishStatus Status, Guid? ImageMediaId);
