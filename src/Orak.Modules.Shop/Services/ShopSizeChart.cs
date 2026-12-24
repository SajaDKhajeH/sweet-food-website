using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A size chart as visitors see it.</summary>
/// <param name="Name">Above the chart.</param>
/// <param name="Kind">What was measured.</param>
/// <param name="Note">Below it, plain text.</param>
/// <param name="Rows">From the smallest size to the largest.</param>
public sealed record ShopSizeChart(string Name, SizeChartKind Kind, string? Note, IReadOnlyList<SizeChartRow> Rows)
{
    /// <summary>The columns: what at least one size has a number for.</summary>
    public IReadOnlyList<BodyMeasure> Measures { get; } = [.. MeasureValues.Known.Where(m => Rows.Any(r => r.Measures[m] is not null))];
}
