using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>A product that a buyer who is signed in has kept (F-SHP-82). A guest keeps them in the browser.</summary>
internal sealed class BuyerFavorite : Entity, ITenantOwned
{
    private BuyerFavorite()
    {
    }

    public BuyerFavorite(Guid buyerId, Guid productId, DateTimeOffset addedAt)
    {
        BuyerId = buyerId;
        ProductId = productId;
        AddedAt = addedAt;
    }

    public Guid TenantId { get; private set; }

    public Guid BuyerId { get; private set; }

    public Guid ProductId { get; private set; }

    /// <summary>Only for the order of the list; what came from a guest differs by milliseconds, to keep its order.</summary>
    public DateTimeOffset AddedAt { get; private set; }
}
