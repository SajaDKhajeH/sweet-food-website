using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Studio.Domain;

/// <summary>A place in the gallery of a work. The first one is its cover.</summary>
internal sealed class PortfolioImage : Entity, ITenantOwned
{
    private PortfolioImage()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ItemId { get; private set; }

    /// <summary>An image of the media module.</summary>
    public Guid MediaAssetId { get; private set; }

    /// <summary>Counted from 1.</summary>
    public int SortOrder { get; private set; }

    internal static PortfolioImage At(int index, Guid mediaAssetId) => new()
    {
        MediaAssetId = mediaAssetId,
        SortOrder = index + 1,
    };
}
