using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Reports;

/// <param name="Method">Null for the payment gateway.</param>
/// <param name="Payments">How many.</param>
/// <param name="ReceivedToman">Their sum.</param>
public sealed record PaymentsReportMethod(ManualPaymentMethod? Method, int Payments, decimal ReceivedToman);
