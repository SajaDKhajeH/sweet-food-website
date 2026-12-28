using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <param name="Reviews">Of one page.</param>
/// <param name="Counts">Of every status, whichever is shown. What there is none of is missing.</param>
public sealed record ReviewPage(IReadOnlyList<ReviewItem> Reviews, IReadOnlyDictionary<ReviewStatus, int> Counts);
