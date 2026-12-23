namespace Orak.Modules.Shop.Reports;

/// <summary>Money of an order that arrived, or that was given back.</summary>
/// <param name="At">When it arrived, or when somebody noted that it went back.</param>
/// <param name="OrderId">Of the order.</param>
/// <param name="ReferenceCode">Of the order.</param>
/// <param name="FullName">Of the buyer; empty when nobody asked for it.</param>
/// <param name="Gateway">The gateway, or the <see cref="Domain.ManualPaymentMethod"/> of a payment by hand.</param>
/// <param name="Reference">Of the bank.</param>
/// <param name="AmountToman">Always positive.</param>
/// <param name="IsRefund">Whether it went back.</param>
public sealed record PaymentsReportItem(
    DateTimeOffset At,
    Guid OrderId,
    string ReferenceCode,
    string FullName,
    string Gateway,
    string? Reference,
    decimal AmountToman,
    bool IsRefund);
