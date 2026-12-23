namespace Orak.Modules.Shop.Reports;

/// <summary>An order that somebody with a mobile number paid and kept, for the reports about buyers.</summary>
internal sealed class Purchase
{
    public required Guid OrderId { get; init; }

    public required string Mobile { get; init; }

    public required DateTimeOffset PaidAt { get; init; }

    /// <summary>For the goods, less what went back.</summary>
    public required decimal NetRial { get; init; }
}
