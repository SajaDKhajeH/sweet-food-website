using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>A photo of a garment at a stage. It may show the buyer, so its image is a private one (ADR-0027).</summary>
internal sealed class SewingPhoto : Entity, ITenantOwned
{
    private SewingPhoto()
    {
    }

    public SewingPhoto(Guid mediaAssetId) => MediaAssetId = mediaAssetId;

    public Guid TenantId { get; private set; }

    public Guid SewingStepId { get; private set; }

    /// <summary>An image of the media module.</summary>
    public Guid MediaAssetId { get; private set; }

    /// <summary>From 1.</summary>
    public int SortOrder { get; private set; }

    internal void MoveTo(int place) => SortOrder = place;
}
