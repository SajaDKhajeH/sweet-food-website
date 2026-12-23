namespace Orak.Modules.Shop.Services;

/// <summary>A shipping method that can be chosen.</summary>
/// <param name="Id">Of the method.</param>
/// <param name="Name">For the buyer.</param>
/// <param name="Description">For the buyer.</param>
/// <param name="PriceToman">Before <paramref name="FreeFromToman"/> is looked at.</param>
/// <param name="IsPaidToCarrier">The price is zero then.</param>
/// <param name="FreeFromToman">Goods for this much are sent free; null when there is no such offer.</param>
public sealed record CheckoutShipping(
    Guid Id, string Name, string? Description, decimal PriceToman, bool IsPaidToCarrier, decimal? FreeFromToman = null)
{
    /// <summary>What a code took off; <see cref="PriceToman"/> is without it.</summary>
    public decimal DiscountToman { get; init; }

    /// <returns>What sending goods for this much costs.</returns>
    public decimal PriceFor(decimal goodsToman) => goodsToman >= FreeFromToman ? 0 : PriceToman;
}
