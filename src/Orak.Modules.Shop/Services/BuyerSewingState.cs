using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>Where the sewn garments of an order are, in one word.</summary>
/// <param name="Stage">Null when they are at different ones.</param>
public sealed record BuyerSewingState(SewingStage? Stage);
