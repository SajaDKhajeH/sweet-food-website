using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>The page of an order for its buyer. Of its history only the times are told, never names or notes.</summary>
/// <param name="Details">What was ordered, and where it goes.</param>
/// <param name="State">Where it is.</param>
/// <param name="IsOfSignedInBuyer">It stands in the list of whoever looks at it.</param>
/// <param name="Times">When it came to a step, as far as that was noted.</param>
/// <param name="Products">By the variant of a line. One that was deleted is missing.</param>
/// <param name="RestPaidToman">What the buyer paid after the deposit (ADR-0026).</param>
public sealed record BuyerOrder(
    OrderDetails Details,
    BuyerOrderState State,
    bool IsOfSignedInBuyer,
    IReadOnlyDictionary<OrderStatus, DateTimeOffset> Times,
    IReadOnlyDictionary<Guid, BoughtProduct> Products,
    decimal RestPaidToman)
{
    /// <summary>The garments that are sewn for the buyer, as far as the shop told something about them.</summary>
    public IReadOnlyList<BuyerSewing> Sewing { get; init; } = [];

    /// <summary>What the buyer can write about; none before it arrived.</summary>
    public IReadOnlyList<ReviewInvitation> Reviews { get; init; } = [];
}
