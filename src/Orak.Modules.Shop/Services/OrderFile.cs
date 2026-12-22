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
public sealed record OrderFile(
    Guid Id,
    string Mobile,
    DateTimeOffset? PaidAt,
    OrderDetails Details,
    IReadOnlyList<OrderFilePayment> Payments,
    OrderStatus? NextStatus,
    bool CanBeCancelled);
