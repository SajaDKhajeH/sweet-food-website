namespace Orak.Modules.Shop.Services;

/// <summary>How many orders wait for something. An order can wait for two things.</summary>
/// <param name="NeedsAction">Those of <see cref="OrderQueue.NeedsAction"/>, each counted once.</param>
/// <param name="ToPrepare">Paid and not begun.</param>
/// <param name="Preparing">Being prepared.</param>
/// <param name="Shipped">On their way.</param>
/// <param name="RefundDue">Money has to be given back.</param>
/// <param name="Total">Every order there is.</param>
public sealed record OrderCounts(int NeedsAction, int ToPrepare, int Preparing, int Shipped, int RefundDue, int Total);
