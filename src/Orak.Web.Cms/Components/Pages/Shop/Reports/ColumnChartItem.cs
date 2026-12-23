namespace Orak.Web.Cms.Components.Pages.Shop.Reports;

/// <param name="Name">Short, for the axis.</param>
/// <param name="Title">In full.</param>
/// <param name="Value">The height.</param>
/// <param name="Text">The value as it is read.</param>
public sealed record ColumnChartItem(string Name, string Title, decimal Value, string Text);
