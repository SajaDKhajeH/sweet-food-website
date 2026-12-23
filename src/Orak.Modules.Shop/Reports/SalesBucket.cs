namespace Orak.Modules.Shop.Reports;

/// <summary>A day of a report, or a Jalali month of a long one.</summary>
public sealed record SalesBucket(DateOnly From, DateOnly To, int Orders, decimal SalesToman, decimal ReturnedToman)
{
    public decimal NetToman => SalesToman - ReturnedToman;
}
