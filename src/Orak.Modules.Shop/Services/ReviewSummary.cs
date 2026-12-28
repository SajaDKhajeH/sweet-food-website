using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>The published reviews of a product, counted.</summary>
/// <param name="Stars">How many gave 1 to 5 stars. What nobody gave is missing.</param>
/// <param name="Fits">How many found the size so. What nobody said is missing.</param>
public sealed record ReviewSummary(IReadOnlyDictionary<int, int> Stars, IReadOnlyDictionary<ReviewFit, int> Fits)
{
    public static readonly ReviewSummary None = new(new Dictionary<int, int>(), new Dictionary<ReviewFit, int>());

    public int Count { get; } = Stars.Values.Sum();

    /// <summary>Null without reviews.</summary>
    public ProductRating? Rating => Count == 0 ? null : new ProductRating(Count, Stars.Sum(s => s.Key * s.Value));

    /// <param name="stars">Null for all of them.</param>
    public int CountOf(int? stars) => stars is { } wanted ? Stars.GetValueOrDefault(wanted) : Count;
}
