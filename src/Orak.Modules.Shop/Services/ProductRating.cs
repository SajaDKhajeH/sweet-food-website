namespace Orak.Modules.Shop.Services;

/// <summary>What the published reviews of a product say in one number.</summary>
/// <param name="Count">At least one: without reviews there is no rating.</param>
/// <param name="Sum">Of the stars.</param>
public sealed record ProductRating(int Count, int Sum)
{
    /// <summary>With one decimal, as it is shown.</summary>
    public decimal Average => Math.Round(Sum / (decimal)Count, 1, MidpointRounding.AwayFromZero);
}
