namespace Orak.Modules.Shop.Reports;

/// <param name="CategoryId">Null for every category.</param>
/// <param name="State">Null for every state.</param>
public sealed record StockReportFilter(Guid? CategoryId = null, StockState? State = null);
