namespace Orak.Modules.Shop.Services;

/// <summary>Money that arrived.</summary>
public sealed record OrderFilePayment(
    Guid Id,
    string Gateway,
    string? BankReference,
    decimal AmountToman,
    DateTimeOffset? VerifiedAt,
    bool RequiresRefund,
    DateTimeOffset? RefundedAt,
    string? RefundReference,
    string? RefundNote)
{
    public bool IsRefundDue => RequiresRefund && RefundedAt is null;
}
