namespace Orak.Modules.Shop.Services;

/// <summary>What can go back of an order.</summary>
/// <param name="Input">The empty form, with the lines something is left of.</param>
/// <param name="LeftToman">Of what the buyer paid or still owes.</param>
/// <param name="RestToman">What the buyer still owes: a return makes that less before money goes back.</param>
/// <param name="Gateways">What the buyer paid through, as stored with the payments: it decides how money goes back.</param>
public sealed record OrderReturnForm(OrderReturnInput Input, decimal LeftToman, decimal RestToman, IReadOnlyList<string> Gateways);
