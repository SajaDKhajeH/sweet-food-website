namespace Orak.Modules.Shop.Reports;

/// <summary>Whole days in Tehran and months of the Jalali calendar.</summary>
public enum ReportPeriod
{
    Today = 1,

    /// <summary>The last seven days, today included.</summary>
    Week = 2,

    /// <summary>From its first day until today.</summary>
    ThisMonth = 3,

    LastMonth = 4,

    /// <summary>From one given day to another.</summary>
    Custom = 5,
}
