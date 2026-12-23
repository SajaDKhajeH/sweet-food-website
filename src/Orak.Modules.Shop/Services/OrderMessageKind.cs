namespace Orak.Modules.Shop.Services;

/// <summary>What an SMS about an order says (SHOP.md §10).</summary>
public enum OrderMessageKind
{
    /// <summary>To the shop.</summary>
    NewToOwner,

    /// <summary>To the buyer, with the link of the order.</summary>
    Paid,

    /// <summary>To the buyer, with the tracking code.</summary>
    Shipped,
}
