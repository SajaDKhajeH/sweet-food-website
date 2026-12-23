namespace Orak.Modules.Shop.Reports;

/// <summary>What became of an order.</summary>
public enum OrderOutcome
{
    /// <summary>Paid, and not cancelled.</summary>
    Sold = 1,

    /// <summary>Its time to pay is not over.</summary>
    Waiting = 2,

    /// <summary>Not paid in time.</summary>
    Expired = 3,

    CancelledUnpaid = 4,

    /// <summary>The money had to go back.</summary>
    CancelledPaid = 5,
}
