namespace Orak.Modules.Shop.Services;

/// <summary>What can go back of an order.</summary>
/// <param name="Input">The empty form, with the lines something is left of.</param>
/// <param name="LeftToman">Of what the buyer paid.</param>
public sealed record OrderReturnForm(OrderReturnInput Input, decimal LeftToman);
