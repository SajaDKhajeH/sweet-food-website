namespace Orak.Modules.Shop.Discounts;

/// <param name="Problem">Why it takes nothing off.</param>
/// <param name="GoodsToman">The goods it counts.</param>
/// <param name="AmountToman">What it takes off them.</param>
/// <param name="Shares">Of each line of the cart, in its order.</param>
internal sealed record OrderDiscountResult(
    CodeProblem Problem, decimal GoodsToman = 0, decimal AmountToman = 0, IReadOnlyList<decimal>? Shares = null);
