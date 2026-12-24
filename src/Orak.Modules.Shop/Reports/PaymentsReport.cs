namespace Orak.Modules.Shop.Reports;

/// <param name="Range">Its days.</param>
/// <param name="Items">The newest first.</param>
/// <param name="Days">Only those with a payment or a refund, the newest first.</param>
/// <param name="Methods">How the money arrived; only what there was.</param>
/// <param name="Due">All that is owed now, whatever the range; the oldest first.</param>
/// <param name="Rests">All that buyers owe after a deposit, whatever the range; the oldest first.</param>
public sealed record PaymentsReport(
    ReportRange Range,
    IReadOnlyList<PaymentsReportItem> Items,
    IReadOnlyList<PaymentsReportDay> Days,
    IReadOnlyList<PaymentsReportMethod> Methods,
    IReadOnlyList<RefundDue> Due,
    IReadOnlyList<RestDue> Rests)
{
    public decimal ReceivedToman => Days.Sum(d => d.ReceivedToman);

    public decimal RefundedToman => Days.Sum(d => d.RefundedToman);

    public decimal RestToman => Rests.Sum(r => r.AmountToman);

    public decimal DueToman => Due.Sum(d => d.AmountToman);
}
