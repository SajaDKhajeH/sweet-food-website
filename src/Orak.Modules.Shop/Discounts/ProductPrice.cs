namespace Orak.Modules.Shop.Discounts;

/// <summary>What a product costs now, with the discounts on it (R-01).</summary>
/// <param name="ListToman">For one unit, without a discount.</param>
/// <param name="Steps">The first counts from zero on. Each of the others is cheaper than the one before it.</param>
public sealed record ProductPrice(decimal ListToman, IReadOnlyList<PriceStep> Steps)
{
    /// <summary>The price of the smallest quantity.</summary>
    public decimal Toman => Steps[0].Toman;

    /// <summary>Whether it is cheaper whatever quantity somebody takes.</summary>
    public bool IsOnSale => Toman < ListToman;

    /// <summary>Whether more of it is cheaper.</summary>
    public bool HasTiers => Steps.Count > 1;

    public static ProductPrice Without(decimal listToman) => new(listToman, [new PriceStep(0, listToman, 0)]);

    public PriceStep At(decimal quantity) => Steps.Last(s => s.From <= quantity);

    /// <returns>The next cheaper step; null when there is none.</returns>
    public PriceStep? After(decimal quantity) => Steps.FirstOrDefault(s => s.From > quantity);
}
