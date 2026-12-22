using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A row of the order list.</summary>
public sealed record OrderItem(
    Guid Id, string ReferenceCode, OrderStatus Status, bool IsRefundDue, string FullName, decimal TotalToman, DateTimeOffset PlacedAt);
