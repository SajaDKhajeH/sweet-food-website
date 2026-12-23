using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>
/// A line in the history of an order, for its staff. When and by whom are the audit fields; nobody means the buyer or
/// the system. It is never changed.
/// </summary>
internal sealed class OrderEvent : Entity, ITenantOwned
{
    private OrderEvent()
    {
    }

    public OrderEvent(Guid orderId, OrderEventKind kind, string? note = null)
    {
        OrderId = orderId;
        Kind = kind;
        Note = note;
    }

    public Guid TenantId { get; private set; }

    public Guid OrderId { get; private set; }

    public OrderEventKind Kind { get; private set; }

    public string? Note { get; private set; }

    /// <summary>The event of a step of the order.</summary>
    public static OrderEventKind KindOf(OrderStatus status) => status switch
    {
        OrderStatus.Paid => OrderEventKind.Paid,
        OrderStatus.Preparing => OrderEventKind.Preparing,
        OrderStatus.Shipped => OrderEventKind.Shipped,
        OrderStatus.Delivered => OrderEventKind.Delivered,
        OrderStatus.Cancelled => OrderEventKind.Cancelled,
        OrderStatus.Expired => OrderEventKind.Expired,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Not a step."),
    };
}
