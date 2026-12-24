using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;

namespace Orak.Web.Public;

/// <summary>The size chart of a garment and "which size do I need?" (SHOP.md §12).</summary>
/// <param name="Chart">What to show.</param>
/// <param name="Offered">The names of the sizes of the garment.</param>
/// <param name="CanAsk">Whether the page has a way to ask the shop.</param>
internal sealed record SizeGuideModel(ShopSizeChart Chart, IReadOnlyList<string> Offered, bool CanAsk)
{
    public const string Id = "size-guide";

    /// <summary>More questions than this nobody answers.</summary>
    private const int MostAsked = 3;

    /// <summary>
    /// What a buyer types to be told a size, those first that decide most; none where the chart is of the garments, because
    /// nobody knows how much wider than the body they are, or where it calls the sizes something else than the garment does.
    /// </summary>
    public IReadOnlyList<BodyMeasure> Asked { get; } = Chart.Kind != SizeChartKind.Body
        || !Offered.Any(size => size == SizeNames.MadeToMeasure || Chart.Rows.Any(r => r.Size == size))
        ? []
        : [.. new[] { BodyMeasure.Bust, BodyMeasure.Waist, BodyMeasure.Hip, BodyMeasure.Height, BodyMeasure.Shoulder }
            .Where(Chart.Measures.Contains).Take(MostAsked)];
}
