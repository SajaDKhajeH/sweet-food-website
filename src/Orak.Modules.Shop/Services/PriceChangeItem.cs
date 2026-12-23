using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A product whose price is about to change.</summary>
/// <param name="Id">Of the product.</param>
/// <param name="Name">Of the product.</param>
/// <param name="CategoryName">Of its category.</param>
/// <param name="Unit">What the price is for.</param>
/// <param name="OldToman">The price the user saw; when it is another one by now, nothing changes.</param>
/// <param name="NewToman">The price to come.</param>
public sealed record PriceChangeItem(
    Guid Id, string Name, string CategoryName, SaleUnit Unit, decimal OldToman, decimal NewToman);
