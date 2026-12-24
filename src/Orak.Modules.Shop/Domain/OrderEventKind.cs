namespace Orak.Modules.Shop.Domain;

/// <summary>What happened to an order. Numeric values are stored in the database.</summary>
public enum OrderEventKind
{
    Paid = 1,
    Preparing = 2,
    Shipped = 3,
    Delivered = 4,
    Cancelled = 5,
    Expired = 6,
    TrackingCodeCorrected = 7,
    RecipientChanged = 8,

    /// <summary>The gateway never said whether the buyer paid.</summary>
    PaymentUnclear = 9,

    /// <summary>Somebody looked such a payment up.</summary>
    PaymentReviewed = 10,

    /// <summary>The money of a payment or a return went back.</summary>
    Refunded = 11,

    MessageRetried = 12,

    /// <summary>Goods or a part of the money go back (<see cref="OrderReturn"/>).</summary>
    Returned = 13,

    /// <summary>Only a note of the staff.</summary>
    Note = 14,

    /// <summary>What was left after the deposit (ADR-0026).</summary>
    RestPaid = 15,

    /// <summary>The buyer was asked for it by SMS.</summary>
    RestAsked = 16,
}
