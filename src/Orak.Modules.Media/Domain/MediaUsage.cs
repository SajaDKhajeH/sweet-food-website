using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Media.Domain;

/// <summary>That something of the tenant shows an image, which therefore cannot be deleted.</summary>
internal sealed class MediaUsage : Entity, ITenantOwned
{
    internal const int OwnerTypeMaxLength = 50;

    private MediaUsage()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid MediaAssetId { get; private set; }

    /// <summary>The name of the entity, such as "ShopProduct".</summary>
    public string OwnerType { get; private set; } = string.Empty;

    public Guid OwnerId { get; private set; }

    internal static MediaUsage Of(Guid assetId, string ownerType, Guid ownerId) => new()
    {
        MediaAssetId = assetId,
        OwnerType = ownerType,
        OwnerId = ownerId,
    };
}
