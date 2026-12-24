namespace Orak.Web.Public;

/// <summary>What the buyer will pay, as far as it is known.</summary>
/// <param name="Amount">In Toman, formatted.</param>
/// <param name="Plus">What comes on top of it, or null.</param>
/// <param name="Now">What of it is paid at once, formatted; null for all of it (ADR-0026).</param>
/// <param name="Rest">The other part, formatted.</param>
internal sealed record CheckoutTotal(string Amount, string? Plus, string? Now = null, string? Rest = null);
