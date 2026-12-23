namespace Orak.Modules.Shop.Reports;

/// <summary>Where the goods went and how; each list has the largest amount first.</summary>
public sealed record PlacesReport(
    ReportRange Range,
    IReadOnlyList<PlacesReportItem> Provinces,
    IReadOnlyList<PlacesReportItem> Cities,
    IReadOnlyList<PlacesReportItem> Methods,
    decimal ShippingToman);
