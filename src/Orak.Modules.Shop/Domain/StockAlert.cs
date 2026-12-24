using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>Somebody waits for a size or colour that is sold out (F-SHP-55). It ends with one message, or with its time.</summary>
internal sealed class StockAlert : Entity, ITenantOwned
{
    // For EF Core.
    private StockAlert()
    {
    }

    public StockAlert(Guid variantId, string mobile, string? ipHash)
    {
        VariantId = variantId;
        Mobile = mobile;
        IpHash = ipHash;
    }

    public Guid TenantId { get; private set; }

    public Guid VariantId { get; private set; }

    /// <summary>Canonical.</summary>
    public string Mobile { get; private set; } = string.Empty;

    /// <summary>Of the visitor, only to limit how many one can leave.</summary>
    public string? IpHash { get; private set; }
}
