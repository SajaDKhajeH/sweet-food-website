namespace Orak.Web.Public;

/// <summary>What the buyer will pay, as far as it is known.</summary>
/// <param name="Amount">In Toman, formatted.</param>
/// <param name="Plus">What comes on top of it, or null.</param>
internal sealed record CheckoutTotal(string Amount, string? Plus);
