using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>A place in the gallery of a product. The first one is the cover.</summary>
internal sealed class ShopProductImage : Entity, ITenantOwned
{
    private ShopProductImage()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ProductId { get; private set; }

    /// <summary>An image of the media module.</summary>
    public Guid MediaAssetId { get; private set; }

    public int SortOrder { get; private set; }

    public bool IsCover { get; private set; }

    internal static ShopProductImage At(int index, Guid mediaAssetId) => new()
    {
        MediaAssetId = mediaAssetId,
        SortOrder = index + 1,
        IsCover = index == 0,
    };
}
