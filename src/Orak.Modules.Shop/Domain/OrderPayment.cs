using System.Linq.Expressions;
using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Shop.Domain;

/// <summary>One visit of the buyer to the gateway. An order can have several, of which one pays it
/// and one what was left after a deposit (ADR-0026).</summary>
internal sealed class OrderPayment : Entity, ITenantOwned
{
    /// <summary>The gateway never said what became of it, and nobody has looked it up yet.</summary>
    public static readonly Expression<Func<OrderPayment, bool>> IsUnclear =
        p => p.Status == OrderPaymentStatus.Failed && p.GivenUpAt != null && p.ReviewedAt == null;

    private OrderPayment()
    {
    }

    public OrderPayment(Guid orderId, string gateway, string gatewayReference, decimal amountRial, DateTimeOffset nextCheckAt, bool isRest = false, string? gatewayToken = null)
    {
        OrderId = orderId;
        Gateway = gateway;
        GatewayReference = gatewayReference;
        GatewayToken = gatewayToken;
        AmountRial = amountRial;
        Status = OrderPaymentStatus.Pending;
        NextCheckAt = nextCheckAt;
        IsRest = isRest;
    }

    /// <summary>
    /// Money the staff got outside the gateway, for an order it made itself (ADR-0020) or as the rest of any order
    /// (ADR-0026). Nobody can be asked about it.
    /// </summary>
    public static OrderPayment ByHand(
        Guid orderId, ManualPaymentMethod method, string? reference, decimal amountRial, DateTimeOffset at, bool isRest = false) => new()
        {
            OrderId = orderId,
            Gateway = method.ToString(),
            GatewayReference = $"manual-{Guid.NewGuid():N}",
            AmountRial = amountRial,
            Status = OrderPaymentStatus.Succeeded,
            VerifiedAt = at,
            BankReference = reference,
            IsRest = isRest,
        };

    public Guid TenantId { get; private set; }

    public Guid OrderId { get; private set; }

    public string Gateway { get; private set; } = string.Empty;

    /// <summary>Unique within the tenant.</summary>
    public string GatewayReference { get; private set; } = string.Empty;

    /// <summary>What else the gateway gave us at the start and wants back with each question; only of some.</summary>
    public string? GatewayToken { get; private set; }

    /// <summary>What the buyer brought back from the gateway and it wants to hear; only of some, and never a proof.</summary>
    public string? GatewayReturn { get; private set; }

    /// <summary>What the gateway was asked for and is verified with.</summary>
    public decimal AmountRial { get; private set; }

    /// <summary>For what was left after a deposit, and not for the order itself.</summary>
    public bool IsRest { get; private set; }

    public OrderPaymentStatus Status { get; private set; }

    /// <summary>When the reconciliation asks the gateway about it (again); null when there is nothing left to ask.</summary>
    public DateTimeOffset? NextCheckAt { get; private set; }

    /// <summary>When the reconciliation stopped waiting for a clear answer: the buyer may have paid.</summary>
    public DateTimeOffset? GivenUpAt { get; private set; }

    /// <summary>When somebody noted what the panel of the gateway says about such a payment.</summary>
    public DateTimeOffset? ReviewedAt { get; private set; }

    public string? ReviewNote { get; private set; }

    public DateTimeOffset? VerifiedAt { get; private set; }

    public string? BankReference { get; private set; }

    /// <summary>When the gateway is told (again) that the goods arrived; null while there is nothing to tell (ADR-0028).</summary>
    public DateTimeOffset? DeliveryReportAt { get; private set; }

    /// <summary>When it accepted that.</summary>
    public DateTimeOffset? DeliveryReportedAt { get; private set; }

    /// <summary>The money arrived, but the order was already paid, could not be kept or was cancelled.</summary>
    public bool RequiresRefund { get; private set; }

    /// <summary>How much of it has to go back; null means all of it.</summary>
    public decimal? RefundAmountRial { get; private set; }

    /// <summary>When the owner noted that the money went back.</summary>
    public DateTimeOffset? RefundedAt { get; private set; }

    public string? RefundReference { get; private set; }

    public string? RefundNote { get; private set; }

    /// <summary>For the question that follows at once; storing it is up to the caller.</summary>
    internal void Return(string data) => GatewayReturn = data;

    internal void ReportDelivery(DateTimeOffset at) => DeliveryReportAt = at;
}
