using Orak.Modules.Shop.Services;

namespace Orak.Web.Public;

/// <summary>The part of a product page about its reviews.</summary>
/// <param name="Slug">Of the product.</param>
/// <param name="Summary">Of the published ones.</param>
/// <param name="Latest">The newest of them.</param>
/// <param name="CanWrite">A buyer finds the form from here.</param>
internal sealed record ProductReviewsModel(string Slug, ReviewSummary Summary, IReadOnlyList<ShownReview> Latest, bool CanWrite);
