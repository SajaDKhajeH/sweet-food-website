using Orak.Modules.Shop.Payments;

namespace Orak.Modules.Shop.Services;

/// <summary>The buyer is back from the gateway.</summary>
/// <param name="AccessToken">Of the order.</param>
/// <param name="Outcome">What the gateway says about the payment.</param>
public sealed record PaymentReturn(string AccessToken, PaymentOutcome Outcome);
