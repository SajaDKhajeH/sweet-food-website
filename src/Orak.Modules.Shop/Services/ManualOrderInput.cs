using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>The form of an order that the staff writes down.</summary>
public sealed class ManualOrderInput
{
    public OrderSource Source { get; set; } = OrderSource.Phone;

    public IReadOnlyList<ManualOrderLineInput> Lines { get; set; } = [];

    /// <summary>For an order over the counter only the name and the number, and both only if the buyer wants.</summary>
    public RecipientInput Recipient { get; set; } = new();

    /// <summary>Not for an order over the counter.</summary>
    public Guid? ShippingMethodId { get; set; }

    /// <summary>What the buyer asked for.</summary>
    public string? Note { get; set; }

    /// <summary>
    /// Whether a part is enough at first for what is sewn to measure. Counts only while the shop takes deposits, and not
    /// over the counter (ADR-0026).
    /// </summary>
    public bool TakesDeposit { get; set; } = true;

    /// <summary>Whether the money is there, or the deposit. An order over the counter always is paid.</summary>
    public bool IsPaid { get; set; }

    public ManualPaymentMethod? PaymentMethod { get; set; }

    /// <summary>Of the transfer or the receipt, if there is one.</summary>
    public string? PaymentReference { get; set; }

    /// <summary>How long the goods are kept for a buyer who has not paid.</summary>
    public int ReservedDays { get; set; } = 1;
}
