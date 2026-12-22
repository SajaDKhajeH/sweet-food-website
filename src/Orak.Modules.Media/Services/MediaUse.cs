namespace Orak.Modules.Media.Services;

/// <param name="OwnerType">The name of the entity that shows the image, such as "ShopProduct".</param>
/// <param name="OwnerId">The id of the entity.</param>
/// <param name="Name">What the tenant calls it; null for what has no name, such as the settings.</param>
public sealed record MediaUse(string OwnerType, Guid OwnerId, string? Name);
