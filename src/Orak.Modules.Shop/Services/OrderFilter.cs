using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <param name="Search">Part of the order code, or a whole mobile number.</param>
/// <param name="Status">Null for every status.</param>
/// <param name="Period">When it was placed.</param>
/// <param name="Queue">Which part of the work.</param>
public sealed record OrderFilter(
    string? Search = null, OrderStatus? Status = null, OrderPeriod Period = OrderPeriod.All, OrderQueue Queue = OrderQueue.All);
