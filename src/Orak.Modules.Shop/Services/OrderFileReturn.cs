using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>Goods or money of an order that go back.</summary>
public sealed record OrderFileReturn(
    Guid Id,
    OrderReturnReason Reason,
    string? Note,
    decimal AmountToman,
    DateTimeOffset At,
    DateTimeOffset? RefundedAt,
    string? RefundReference,
    IReadOnlyList<OrderFileReturnLine> Lines)
{
    public bool IsRefundDue => AmountToman > 0 && RefundedAt is null;
}
