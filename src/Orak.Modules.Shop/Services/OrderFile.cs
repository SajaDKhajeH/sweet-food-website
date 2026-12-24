using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>Everything the staff needs to handle an order.</summary>
/// <param name="Id">Of the order.</param>
/// <param name="Mobile">Not masked, unlike in <paramref name="Details"/>.</param>
/// <param name="PaidAt">When the payment was verified.</param>
/// <param name="Details">What the buyer sees too.</param>
/// <param name="Payments">Those that were made, the first one first.</param>
/// <param name="NextStatus">What can happen to it next; null at the end and while it is not paid.</param>
/// <param name="CanBeCancelled">By the owner.</param>
/// <param name="CanChangeRecipient">The parcel is not on its way yet.</param>
/// <param name="CanBeReturned">Goods or money of it, by the owner.</param>
/// <param name="CanBePaidByHand">The staff made it and may note that the money is there.</param>
/// <param name="Source">Where the order came from.</param>
/// <param name="CancelReason">Only of one that was cancelled.</param>
/// <param name="PlacedBy">Who of the staff made it.</param>
/// <param name="Attempts">Visits to the gateway that have not paid, the first one first.</param>
/// <param name="Returns">What went back, the first one first.</param>
/// <param name="Messages">The SMS about it that are still kept.</param>
/// <param name="History">What happened, the newest first.</param>
/// <param name="EarlierPurchases">How many orders the same number paid before this one, those cancelled left out.</param>
/// <param name="AccessToken">Of the page of the buyer.</param>
/// <param name="RefundableToman">The money of the buyer that is with the shop, and goes back when the order is cancelled.</param>
public sealed record OrderFile(
    Guid Id,
    string Mobile,
    DateTimeOffset? PaidAt,
    OrderDetails Details,
    IReadOnlyList<OrderFilePayment> Payments,
    OrderStatus? NextStatus,
    bool CanBeCancelled,
    bool CanChangeRecipient,
    bool CanBeReturned,
    bool CanBePaidByHand,
    OrderSource Source,
    OrderCancelReason? CancelReason,
    string? PlacedBy,
    IReadOnlyList<OrderFileAttempt> Attempts,
    IReadOnlyList<OrderFileReturn> Returns,
    IReadOnlyList<OrderFileMessage> Messages,
    IReadOnlyList<OrderFileEvent> History,
    int EarlierPurchases,
    string AccessToken,
    decimal RefundableToman)
{
    /// <returns>When a step was taken; null when it was not, or before the history began.</returns>
    public DateTimeOffset? TimeOf(OrderEventKind step) => History.FirstOrDefault(e => e.Kind == step)?.At;
}
