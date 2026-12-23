namespace Orak.Modules.Shop.Reports;

public sealed record PaymentsReportDay(DateOnly Day, int Payments, decimal ReceivedToman, decimal RefundedToman);
