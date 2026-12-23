using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Reports;

/// <summary>A paid order that should have been sent.</summary>
public sealed record WaitingOrder(Guid Id, string ReferenceCode, string FullName, OrderStatus Status, DateTimeOffset PaidAt);
