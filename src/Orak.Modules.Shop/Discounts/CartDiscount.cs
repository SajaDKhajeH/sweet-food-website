namespace Orak.Modules.Shop.Discounts;

/// <summary>What is taken off the goods of a whole cart.</summary>
/// <param name="Id">The discount.</param>
/// <param name="Name">For the buyer when there is no code.</param>
/// <param name="Code">Null for one that comes by itself.</param>
/// <param name="AmountToman">Off all goods together.</param>
/// <param name="Shares">Of each line, in the order of the cart.</param>
public sealed record CartDiscount(Guid Id, string Name, string? Code, decimal AmountToman, IReadOnlyList<decimal> Shares);
