namespace Orak.Modules.Shop.Services;

/// <summary>How many orders wait for something. An order can wait for several things.</summary>
/// <param name="NeedsAction">Those of <see cref="OrderQueue.NeedsAction"/>, each counted once.</param>
/// <param name="ToPrepare">Paid and not begun.</param>
/// <param name="Preparing">Being prepared.</param>
/// <param name="Shipped">On their way.</param>
/// <param name="RefundDue">Money has to be given back.</param>
/// <param name="PaymentUnclear">A payment has to be looked up at the gateway.</param>
/// <param name="MessageFailed">A message about it did not arrive lately. Not a part of <paramref name="NeedsAction"/>.</param>
/// <param name="RestDue">The buyer still owes a part. Not a part of <paramref name="NeedsAction"/>: the shop waits.</param>
/// <param name="Total">Every order there is.</param>
public sealed record OrderCounts(
    int NeedsAction, int ToPrepare, int Preparing, int Shipped, int RefundDue, int PaymentUnclear, int MessageFailed, int RestDue, int Total);
