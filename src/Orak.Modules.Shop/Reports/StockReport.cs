namespace Orak.Modules.Shop.Reports;

/// <summary>Of what visitors can see: published products and their active colours. All numbers are of the filter's category.</summary>
/// <param name="Items">The least stock first, one page of them.</param>
/// <param name="TotalCount">On all pages.</param>
/// <param name="SoldOut">How many have nothing left.</param>
/// <param name="Low">How many have some, but not enough.</param>
/// <param name="Metres">Of everything that is sold by the metre.</param>
/// <param name="Pieces">Of everything that is sold by the piece.</param>
/// <param name="ValueToman">At the prices of today; null for somebody who may not see money.</param>
/// <param name="Waiting">What most people wait for, of all categories, at most <see cref="StockReportService.MaxWaiting"/>.</param>
public sealed record StockReport(
    IReadOnlyList<StockReportItem> Items,
    int TotalCount,
    int SoldOut,
    int Low,
    decimal Metres,
    decimal Pieces,
    decimal? ValueToman,
    IReadOnlyList<StockWaiting> Waiting);
