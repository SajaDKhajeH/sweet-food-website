using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>Another product that the staff would wear with this one.</summary>
internal sealed class ShopProductMatch : Entity, ITenantOwned
{
    private ShopProductMatch()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ProductId { get; private set; }

    public Guid MatchedProductId { get; private set; }

    public int SortOrder { get; private set; }

    internal static ShopProductMatch At(int index, Guid matchedProductId) => new()
    {
        MatchedProductId = matchedProductId,
        SortOrder = index + 1,
    };
}
