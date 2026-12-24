namespace Orak.Modules.Shop.Services;

/// <summary>The part of the work an order is in, as the staff goes through it.</summary>
public enum OrderQueue
{
    All = 0,

    /// <summary>Paid and not begun, with money that has to be given back or with a payment to look up.</summary>
    NeedsAction = 1,

    Preparing = 2,
    Shipped = 3,

    /// <summary>An SMS about it did not arrive lately.</summary>
    MessageFailed = 4,

    /// <summary>The buyer still owes what was left after the deposit (ADR-0026).</summary>
    RestDue = 5,
}
