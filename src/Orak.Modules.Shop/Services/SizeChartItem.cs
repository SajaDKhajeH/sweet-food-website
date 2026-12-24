using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>A size chart in a list of the staff.</summary>
/// <param name="Sizes">Their names, in the order of the chart.</param>
/// <param name="ProductCount">How many products show it.</param>
public sealed record SizeChartItem(Guid Id, string Name, SizeChartKind Kind, IReadOnlyList<string> Sizes, int ProductCount);
