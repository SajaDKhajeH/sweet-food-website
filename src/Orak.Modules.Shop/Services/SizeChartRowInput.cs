using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

public sealed class SizeChartRowInput
{
    public string? Size { get; set; }

    /// <summary>In centimetres, by measure; an empty one is not shown.</summary>
    public Dictionary<BodyMeasure, string?> Values { get; init; } = [];
}
