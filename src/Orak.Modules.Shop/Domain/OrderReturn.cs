using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>
/// A part of a paid order that goes back: goods, money or both. The money goes back outside this system and is noted
/// here. An order can have several.
/// </summary>
internal sealed class OrderReturn : Entity, ITenantOwned
{
    private OrderReturn()
    {
    }

    public OrderReturn(Guid orderId, OrderReturnReason reason, string? note, decimal otherAmountRial, IEnumerable<OrderReturnLine> lines)
    {
        OrderId = orderId;
        Reason = reason;
        Note = note;
        foreach (var line in lines)
        {
            Lines.Add(line);
        }

        AmountRial = otherAmountRial + Lines.Sum(l => l.AmountRial);
    }

    public Guid TenantId { get; private set; }

    public Guid OrderId { get; private set; }

    public OrderReturnReason Reason { get; private set; }

    public string? Note { get; private set; }

    /// <summary>What the buyer gets: that of the lines and, for example, the shipping.</summary>
    public decimal AmountRial { get; private set; }

    /// <summary>The part of it that the buyer had not paid yet and now does not owe any more (ADR-0026).</summary>
    public decimal OffRestRial { get; private set; }

    /// <summary>The part of it that goes back as money.</summary>
    public decimal RefundRial => AmountRial - OffRestRial;

    /// <summary>When the owner noted that the money went back.</summary>
    public DateTimeOffset? RefundedAt { get; private set; }

    public string? RefundReference { get; private set; }

    public ICollection<OrderReturnLine> Lines { get; } = [];

    /// <param name="restRial">What the buyer still owes.</param>
    public void SettleWith(decimal restRial) => OffRestRial = Math.Min(AmountRial, restRial);

    public void MarkRefunded(DateTimeOffset at, string reference) => (RefundedAt, RefundReference) = (at, reference);
}
