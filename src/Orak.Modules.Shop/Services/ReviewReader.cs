using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Caching;

namespace Orak.Modules.Shop.Services;

/// <summary>What visitors see of the reviews: the published ones, and nothing where the shop does not want them (SHOP.md §13).</summary>
public sealed class ReviewReader(OrakDbContext db, ITenantCache cache)
{
    /// <summary>On the page of the product.</summary>
    public const int LatestCount = 4;

    /// <summary>On the page with all of them.</summary>
    public const int PageSize = 10;

    private bool? _areOffered;

    // The average is stored nowhere, so it can never differ from the reviews.
    private IQueryable<ProductReview> Approved => db.Set<ProductReview>().AsNoTracking().Where(r => r.Status == ReviewStatus.Approved);

    /// <summary>Asked once for a page and not within each query: the database would look it up again for every review.</summary>
    public async Task<bool> AreOfferedAsync(CancellationToken ct) =>
        _areOffered ??= !await db.Set<ShopSettings>().AnyAsync(s => !s.OffersReviews, ct);

    /// <returns>The name of a product that visitors can open.</returns>
    public Task<string?> FindProductNameAsync(string slug, CancellationToken ct) =>
        ShopCatalogReader.Published(db).Where(p => p.Slug == slug).Select(p => p.Name).SingleOrDefaultAsync(ct);

    /// <summary>Of a product that visitors can open.</summary>
    public async Task<ReviewSummary> SummarizeAsync(string slug, CancellationToken ct)
    {
        if (!await AreOfferedAsync(ct))
        {
            return ReviewSummary.None;
        }

        var rows = await Of(slug)
            .GroupBy(r => new { r.Rating, r.Fit })
            .Select(g => new { g.Key.Rating, g.Key.Fit, Count = g.Count() })
            .ToListAsync(ct);
        return rows.Count == 0
            ? ReviewSummary.None
            : new ReviewSummary(
                rows.GroupBy(r => r.Rating).ToDictionary(g => g.Key, g => g.Sum(r => r.Count)),
                rows.Where(r => r.Fit is not null).GroupBy(r => r.Fit!.Value).ToDictionary(g => g.Key, g => g.Sum(r => r.Count)));
    }

    /// <param name="slug">Of the product.</param>
    /// <param name="stars">Only those with so many; null for all.</param>
    /// <param name="page">Counted from 1.</param>
    /// <param name="size">How many are on a page.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The newest first.</returns>
    public async Task<IReadOnlyList<ShownReview>> ListAsync(string slug, int? stars, int page, int size, CancellationToken ct) =>
        !await AreOfferedAsync(ct) ? [] : await Of(slug)
            .Where(r => stars == null || r.Rating == stars)
            .OrderByDescending(r => r.WrittenAt).ThenByDescending(r => r.Id)
            .Skip((page - 1) * size).Take(size)
            .Join(
                db.Set<OrderLine>(),
                r => r.OrderLineId,
                l => l.Id,
                (r, l) => new { Review = r, l.ColorName, l.SizeName })
            .OrderByDescending(x => x.Review.WrittenAt).ThenByDescending(x => x.Review.Id)
            .Select(x => new ShownReview(
                x.Review.Rating, x.Review.DisplayName, x.Review.WrittenAt, x.ColorName, x.SizeName, x.Review.Fit, x.Review.Text, x.Review.Reply))
            .ToListAsync(ct);

    /// <summary>For the cards: of every product with a published review, in one query for the whole shop.</summary>
    internal async Task<IReadOnlyDictionary<Guid, ProductRating>> RatingsAsync(CancellationToken ct) =>
        await cache.GetOrReadAsync(
            "ratings",
            async token =>
            {
                var ratings = await Approved.GroupBy(r => r.ProductId)
                    .Select(g => new { g.Key, Count = g.Count(), Sum = g.Sum(r => r.Rating) })
                    .ToDictionaryAsync(g => g.Key, g => new ProductRating(g.Count, g.Sum), token);

                // Last, so that a shop without reviews is not asked.
                return ratings.Count == 0 || await AreOfferedAsync(token) ? ratings : [];
            },
            ct);

    private IQueryable<ProductReview> Of(string slug) =>
        Approved.Where(r => ShopCatalogReader.Published(db).Any(p => p.Id == r.ProductId && p.Slug == slug));
}
