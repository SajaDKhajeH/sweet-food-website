using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>What the buyer is told first about an order: where it is, what comes next and what becomes of the money.</summary>
/// <param name="Status">Where it is now.</param>
/// <param name="Since">When it got there; null when nobody noted it.</param>
/// <param name="ReservedUntil">When the time for the payment ends.</param>
/// <param name="CanBePaid">It waits for a payment and its time is not over.</param>
/// <param name="RefundDueToman">What the shop still has to give back.</param>
/// <param name="RefundedToman">What it gave back.</param>
/// <param name="IsSent">False for a sale over the counter, which has no address and no steps.</param>
/// <param name="RestDueToman">What is owed now after a deposit (ADR-0026).</param>
/// <param name="KeptToman">Of an order that was cancelled, what the shop kept for its work.</param>
public sealed record BuyerOrderState(
    OrderStatus Status,
    DateTimeOffset? Since,
    DateTimeOffset ReservedUntil,
    bool CanBePaid,
    decimal RefundDueToman,
    decimal RefundedToman,
    bool IsSent,
    decimal RestDueToman,
    decimal KeptToman)
{
    /// <summary>Null while nothing is sewn, or the shop has not told anything about it.</summary>
    public BuyerSewingState? Sewing { get; init; }
}
