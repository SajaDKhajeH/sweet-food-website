namespace Orak.Modules.Shop.Payments;

/// <param name="Id">Of the product.</param>
/// <param name="Name">As in the order.</param>
/// <param name="Category">Of the shop.</param>
/// <param name="Count">Whole pieces; 1 for a length, whose <paramref name="AmountRial"/> is the price of all of it.</param>
/// <param name="AmountRial">Of one.</param>
public sealed record PaymentItem(string Id, string Name, string Category, int Count, decimal AmountRial);
