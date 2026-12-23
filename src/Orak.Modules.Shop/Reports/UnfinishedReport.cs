using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Reports;

/// <summary>What became of the orders that were placed in some days. Amounts are in Toman, without the shipping.</summary>
/// <param name="Range">Its days.</param>
/// <param name="Placed">All of them.</param>
/// <param name="Outcomes">Each one there is, with its orders and their amount.</param>
/// <param name="Reasons">Why orders were cancelled; null where nobody said it.</param>
public sealed record UnfinishedReport(
    ReportRange Range,
    int Placed,
    IReadOnlyList<(OrderOutcome Outcome, int Orders, decimal AmountToman)> Outcomes,
    IReadOnlyList<(OrderCancelReason? Reason, int Orders, decimal AmountToman)> Reasons);
