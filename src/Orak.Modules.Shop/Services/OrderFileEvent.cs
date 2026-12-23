using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A line of the history of an order.</summary>
/// <param name="ActorName">Null for the buyer, the system or an account that is gone.</param>
public sealed record OrderFileEvent(OrderEventKind Kind, DateTimeOffset At, string? ActorName, string? Note);
