using Orak.Modules.Shop.Services;

namespace Orak.Web.Public;

/// <param name="Slug">Of the product.</param>
/// <param name="Summary">With at least one review.</param>
/// <param name="Stars">What the list shows; null for all.</param>
internal sealed record ReviewSummaryModel(string Slug, ReviewSummary Summary, int? Stars = null)
{
    // With fewer, the bars say less than the reviews themselves.
    private const int MinForBars = 6;
    private const int MinForFit = 3;

    public bool HasBars => Summary.Count >= MinForBars;

    public int FitCount { get; } = Summary.Fits.Values.Sum();

    public bool HasFit => FitCount >= MinForFit;

    public static int Percent(int part, int whole) => (int)Math.Round(part * 100m / whole, MidpointRounding.AwayFromZero);
}
