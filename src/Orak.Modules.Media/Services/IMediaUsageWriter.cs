namespace Orak.Modules.Media.Services;

/// <summary>For the services that store references to images: an image they report cannot be deleted (F-MED-06).</summary>
public interface IMediaUsageWriter
{
    /// <summary>
    /// Replaces what is known about the images of an owner. The caller saves the change together with the owner, in a
    /// transaction that must be open already: until its end nobody can delete the images.
    /// </summary>
    /// <param name="ownerType">The name of the entity, such as "ShopProduct".</param>
    /// <param name="ownerId">The id of the entity.</param>
    /// <param name="assetIds">Every image it shows now; none when the owner is deleted.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <param name="arePrivate">
    /// Whether they are those of <see cref="IPrivateImages"/>. One of the other kind is not found, so that a photo of a
    /// customer never ends up on the site.
    /// </param>
    /// <returns>False, and nothing changed, when one of the images does not exist or was deleted.</returns>
    Task<bool> SetAsync(string ownerType, Guid ownerId, IEnumerable<Guid> assetIds, CancellationToken ct, bool arePrivate = false);
}
