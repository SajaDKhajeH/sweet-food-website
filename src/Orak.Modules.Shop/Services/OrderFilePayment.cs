namespace Orak.Modules.Shop.Services;

/// <summary>Money that arrived.</summary>
/// <param name="RefundToman">What has to go back, when something has to.</param>
/// <param name="DeliveryReportedAt">When the gateway accepted that the goods arrived; only of one that wants to know.</param>
/// <param name="AwaitsDelivery">The gateway pays the shop only after it has heard that.</param>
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
    decimal RefundToman,
    DateTimeOffset? DeliveryReportedAt,
    bool AwaitsDelivery)
{
    public bool IsRefundDue => RequiresRefund && RefundedAt is null;
}
