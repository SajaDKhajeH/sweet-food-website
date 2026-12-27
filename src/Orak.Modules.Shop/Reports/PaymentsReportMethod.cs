using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Payments;

namespace Orak.Modules.Shop.Reports;

/// <param name="Method">Null for a payment on the site.</param>
/// <param name="Online">Null for one outside it.</param>
/// <param name="Payments">How many.</param>
/// <param name="ReceivedToman">Their sum.</param>
public sealed record PaymentsReportMethod(ManualPaymentMethod? Method, OnlinePaymentMethod? Online, int Payments, decimal ReceivedToman);
