namespace Orak.Modules.Shop.Reports;

/// <summary>How long buyers waited for their parcel to leave.</summary>
/// <param name="Range">Its days: those the parcels left in.</param>
/// <param name="Shipped">How many left.</param>
/// <param name="Average">From the payment; null when none left.</param>
/// <param name="Before">The average of the days before that they are compared with.</param>
/// <param name="ByDays">How many left within one day, two, three, and later than that.</param>
/// <param name="Waiting">Now, whatever the range: those that were paid too long ago, the oldest first.</param>
public sealed record ShippingSpeedReport(
    ReportRange Range,
    int Shipped,
    TimeSpan? Average,
    TimeSpan? Before,
    IReadOnlyList<int> ByDays,
    IReadOnlyList<WaitingOrder> Waiting);
