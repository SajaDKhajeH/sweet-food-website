using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>Goods or money of an order that go back.</summary>
/// <param name="AmountToman">What the buyer gets for it.</param>
/// <param name="RefundToman">The part of that which goes back as money; the other part was still owed.</param>
public sealed record OrderFileReturn(
    Guid Id,
    OrderReturnReason Reason,
    string? Note,
    decimal AmountToman,
    decimal RefundToman,
    DateTimeOffset At,
    DateTimeOffset? RefundedAt,
    string? RefundReference,
    IReadOnlyList<OrderFileReturnLine> Lines)
{
    public bool IsRefundDue => RefundToman > 0 && RefundedAt is null;
}
