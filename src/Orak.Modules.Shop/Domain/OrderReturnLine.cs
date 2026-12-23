using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

internal sealed class OrderReturnLine : Entity, ITenantOwned
{
    private OrderReturnLine()
    {
    }

    public OrderReturnLine(Guid orderLineId, decimal quantity, decimal amountRial, bool isRestocked)
    {
        OrderLineId = orderLineId;
        Quantity = quantity;
        AmountRial = amountRial;
        IsRestocked = isRestocked;
    }

    public Guid TenantId { get; private set; }

    public Guid OrderReturnId { get; private set; }

    public Guid OrderLineId { get; private set; }

    /// <summary>In the unit of the line.</summary>
    public decimal Quantity { get; private set; }

    public decimal AmountRial { get; private set; }

    /// <summary>It can be sold again and went back into the stock.</summary>
    public bool IsRestocked { get; private set; }
}
