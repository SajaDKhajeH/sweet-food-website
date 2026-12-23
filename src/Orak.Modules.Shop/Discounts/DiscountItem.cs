using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Discounts;

/// <summary>A discount in the list of the owner.</summary>
/// <param name="Id">The discount.</param>
/// <param name="Kind">How it reaches the buyer.</param>
/// <param name="Name">For the owner.</param>
/// <param name="State">Whether it counts now.</param>
/// <param name="ValueKind">What it takes off.</param>
/// <param name="Value">Percent or Toman; null for free shipping and with <paramref name="Tiers"/>.</param>
/// <param name="MaxAmountToman">The most a percentage takes off.</param>
/// <param name="MinGoodsToman">What the goods have to cost.</param>
/// <param name="Scope">Which goods.</param>
/// <param name="TargetNames">Of the categories or products.</param>
/// <param name="SaleUnit">What the tiers count.</param>
/// <param name="Tiers">From which quantity how many percent.</param>
/// <param name="StartsAt">Null for no start.</param>
/// <param name="EndsAt">The first moment without it; null for no end.</param>
/// <param name="Code">Of a code.</param>
/// <param name="MaxUses">How many orders can use the code.</param>
/// <param name="Orders">The orders that have it and were not cancelled, also those that are not paid yet.</param>
/// <param name="SalesToman">What was paid for the goods it was for.</param>
public sealed record DiscountItem(
    Guid Id,
    DiscountKind Kind,
    string Name,
    DiscountState State,
    DiscountValueKind ValueKind,
    decimal? Value,
    decimal? MaxAmountToman,
    decimal? MinGoodsToman,
    DiscountScope Scope,
    IReadOnlyList<string> TargetNames,
    SaleUnit? SaleUnit,
    IReadOnlyList<(decimal From, decimal Percent)> Tiers,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    string? Code,
    int? MaxUses,
    int Orders,
    decimal SalesToman);
