namespace Orak.Modules.Shop.Services;

/// <summary>Money that arrived.</summary>
/// <param name="RefundToman">What has to go back, when something has to.</param>
public sealed record OrderFilePayment(
    Guid Id,
    string Gateway,
    string? BankReference,
    decimal AmountToman,
    DateTimeOffset? VerifiedAt,
    bool RequiresRefund,
    DateTimeOffset? RefundedAt,
    string? RefundReference,
    string? RefundNote,
    decimal RefundToman)
{
    public bool IsRefundDue => RequiresRefund && RefundedAt is null;
}
