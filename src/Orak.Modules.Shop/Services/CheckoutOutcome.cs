using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Services;

/// <summary>Either an order or the reason why there is none.</summary>
/// <param name="AccessToken">Of the order; null when there is none.</param>
/// <param name="IsCartChanged">Something in the cart cannot be bought any more; the cart page says what.</param>
/// <param name="IsPriceChanged">The buyer has to see the new prices first.</param>
/// <param name="Errors">By the property of the input.</param>
public sealed record CheckoutOutcome(
    string? AccessToken = null,
    bool IsCartChanged = false,
    bool IsPriceChanged = false,
    IReadOnlyDictionary<string, Error>? Errors = null);
