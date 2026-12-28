using Microsoft.EntityFrameworkCore;
using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Shop.Services;

/// <summary>
/// Where a buyer reviews what arrived (F-SHP-67). The link of the order proves the purchase, and it leads to the reviews
/// that were written with this order only: anybody can order for the number of somebody else.
/// </summary>
public sealed class ReviewForm(
    OrakDbContext db, IMediaReader media, ICacheInvalidationPublisher cache, TenantModules modules, TimeProvider clock)
{
    /// <summary>Key in the details of a validation error: the property that caused it.</summary>
    public const string ErrorField = ShopErrors.Field;

    // The buyer in another window, or the staff, can be quicker; not again and again.
    private const int MaxAttempts = 3;

    /// <summary>What a page says about a form that was open for too long.</summary>
    public static Error Expired => ShopErrors.ReviewFormExpired;

    /// <param name="accessToken">Of the order.</param>
    /// <param name="lineNumber">What of it.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>Null when there is nothing to review: unknown, not here yet, or reviewed with another order.</returns>
    public async Task<ReviewSubject?> FindAsync(string accessToken, int lineNumber, CancellationToken ct)
    {
        if (await FindGoodsAsync(accessToken, lineNumber, ct) is not { } goods)
        {
            return null;
        }

        var review = await Of(goods).AsNoTracking().SingleOrDefaultAsync(ct);
        if (review is not null && !await IsOfOrderAsync(review, goods, ct))
        {
            return null;
        }

        var line = goods.Line;
        var product = await db.Set<ShopProduct>().AsNoTracking()
            .Where(p => p.Id == line.ProductId)
            .Select(p => new
            {
                Slug = ShopCatalogReader.Published(db).Any(x => x.Id == p.Id) ? p.Slug : null,
                ImageId = p.Variants.Where(v => v.Id == line.VariantId).Select(v => v.ImageMediaId).FirstOrDefault()
                    ?? p.Images.Where(i => i.IsCover).Select(i => (Guid?)i.MediaAssetId).FirstOrDefault(),
            })
            .SingleAsync(ct);
        return new ReviewSubject(
            new GoodsName(line.ProductName, line.ColorName, line.SizeName),
            product.ImageId is { } image ? (await media.FindAsync([image], ct)).GetValueOrDefault(image) : null,
            product.Slug,
            line.SaleUnit,
            AsksFit(line),
            FirstName(goods.FullName),
            review is null
                ? null
                : new OwnReview(review.Status, review.Rating, review.Fit, review.Text, review.DisplayName, review.RejectReason));
    }

    /// <summary>Stores the review, or changes the one there is. Either way the staff looks at it first.</summary>
    /// <returns>Whether visitors saw it until now, so that their pages have to change; or every problem, each with its <see cref="ErrorField"/>.</returns>
    public async Task<Result<bool>> SaveAsync(string accessToken, int lineNumber, ReviewInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (await FindGoodsAsync(accessToken, lineNumber, ct) is not { } goods)
        {
            return Result.Failure<bool>(ShopErrors.ReviewNotFound);
        }

        var fields = new CatalogFields();
        if (input.Rating is not (>= 1 and <= ReviewInput.MaxRating))
        {
            fields.Fail(ShopErrors.ReviewRatingRequired, nameof(input.Rating));
        }

        var text = fields.Text(ReviewRules.Clean(input.Text), ReviewInput.TextMaxLength, nameof(input.Text));
        var name = fields.Text(ReviewRules.Clean(input.DisplayName)?.Replace('\n', ' '), ReviewInput.NameMaxLength, nameof(input.DisplayName));
        if (fields.Error is { } error)
        {
            return Result.Failure<bool>(error);
        }

        var fit = AsksFit(goods.Line) && input.Fit is { } said && Enum.IsDefined(said) ? said : (ReviewFit?)null;
        return await ChangeAsync(goods, review =>
        {
            if (review is null)
            {
                review = new ProductReview(goods.Line.Id, goods.Line.ProductId, goods.Mobile);
                db.Add(review);
            }

            review.TryWrite(input.Rating!.Value, Seen(text), Seen(name), fit, clock.GetUtcNow());
        }, ct);
    }

    /// <returns>As <see cref="SaveAsync"/>. A success as well when there is none any more.</returns>
    public async Task<Result<bool>> DeleteAsync(string accessToken, int lineNumber, CancellationToken ct) =>
        await FindGoodsAsync(accessToken, lineNumber, ct) is not { } goods
            ? Result.Failure<bool>(ShopErrors.ReviewNotFound)
            : await ChangeAsync(goods, review =>
            {
                if (review is not null)
                {
                    db.Remove(review);
                }
            }, ct);

    /// <summary>Where a buyer who is signed in writes about a product.</summary>
    /// <returns>The order and its line; null when nothing of it arrived.</returns>
    public async Task<(string AccessToken, int LineNumber)?> FindLineAsync(string slug, SignedInBuyer buyer, CancellationToken ct)
    {
        var found = await ReviewRules.Arrived(db, clock.GetUtcNow())
            .Where(o => o.BuyerId == buyer.Id || o.Mobile == buyer.Mobile)
            .Join(
                db.Set<OrderLine>().Where(l => ShopCatalogReader.Published(db).Any(p => p.Id == l.ProductId && p.Slug == slug)),
                o => o.Id,
                l => l.OrderId,
                (o, l) => new
                {
                    o.AccessToken,
                    o.CreatedAt,
                    l.LineNumber,
                    IsReviewed = db.Set<ProductReview>().Any(r => r.ProductId == l.ProductId && r.Mobile == o.Mobile),
                    IsReviewedHere = db.Set<ProductReview>().Any(r => r.ProductId == l.ProductId && r.Mobile == o.Mobile
                        && db.Set<OrderLine>().Any(x => x.Id == r.OrderLineId && x.OrderId == o.Id)),
                })
            .Where(x => x.IsReviewedHere || !x.IsReviewed)
            .OrderByDescending(x => x.IsReviewedHere).ThenByDescending(x => x.CreatedAt).ThenBy(x => x.LineNumber)
            .FirstOrDefaultAsync(ct);
        return found is null ? null : (found.AccessToken, found.LineNumber);
    }

    /// <param name="order">With its lines.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>Each product of the order once; none while the buyer does not have them.</returns>
    internal async Task<IReadOnlyList<ReviewInvitation>> InviteAsync(Order order, CancellationToken ct)
    {
        if (order.Status is not (OrderStatus.Shipped or OrderStatus.Delivered)
            || !await ReviewRules.Arrived(db, clock.GetUtcNow()).AnyAsync(o => o.Id == order.Id, ct))
        {
            return [];
        }

        var products = order.Lines.Select(l => l.ProductId).Distinct().ToList();
        var reviews = await db.Set<ProductReview>().AsNoTracking()
            .Where(r => products.Contains(r.ProductId) && r.Mobile == order.Mobile)
            .Select(r => new { r.ProductId, r.OrderLineId, r.Status, r.Rating })
            .ToDictionaryAsync(r => r.ProductId, ct);
        var lines = order.Lines.Select(l => l.Id).ToHashSet();
        return
        [
            .. from line in order.Lines.OrderBy(l => l.LineNumber).DistinctBy(l => l.ProductId)
               let review = reviews.GetValueOrDefault(line.ProductId)
               where review is null || lines.Contains(review.OrderLineId)
               select new ReviewInvitation(line.LineNumber, line.VariantId, line.ProductName, review?.Status, review?.Rating ?? 0),
        ];
    }

    /// <returns>Those of the orders with something that arrived and has no review yet.</returns>
    internal async Task<IReadOnlySet<Guid>> FindUnreviewedAsync(IReadOnlyCollection<Order> orders, CancellationToken ct)
    {
        var ids = orders.Where(o => o.Status is OrderStatus.Shipped or OrderStatus.Delivered).Select(o => o.Id).ToList();
        return ids.Count == 0
            ? new HashSet<Guid>()
            : await ReviewRules.Arrived(db, clock.GetUtcNow())
                .Where(o => ids.Contains(o.Id) && db.Set<OrderLine>().Any(l => l.OrderId == o.Id
                    && !db.Set<ProductReview>().Any(r => r.ProductId == l.ProductId && r.Mobile == o.Mobile)))
                .Select(o => o.Id)
                .ToHashSetAsync(ct);
    }

    /// <summary>What shows nothing is nothing: a text of joiners only.</summary>
    private static string? Seen(string? text) => string.IsNullOrWhiteSpace(text?.Trim('\u200B', '\u200C', '\u200D', '\u200E', '\u200F', '\uFEFF')) ? null : text;

    private static string FirstName(string fullName)
    {
        var name = fullName.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
        return name.Length <= ReviewInput.NameMaxLength ? name : string.Empty;
    }

    /// <summary>What is sewn to measure has no size that others could choose by it.</summary>
    private bool AsksFit(OrderLine line) =>
        modules.Has(VerticalModule.Clothing) && line.SizeName is not (null or SizeNames.MadeToMeasure);

    private async Task<Goods?> FindGoodsAsync(string accessToken, int lineNumber, CancellationToken ct) =>
        accessToken.Length != CheckoutService.AccessTokenLength
            ? null
            : await ReviewRules.Arrived(db, clock.GetUtcNow())
                .Where(o => o.AccessToken == accessToken)
                .Join(
                    db.Set<OrderLine>().Where(l => l.LineNumber == lineNumber),
                    o => o.Id,
                    l => l.OrderId,
                    (o, l) => new Goods(l, o.Mobile, o.FullName))
                .SingleOrDefaultAsync(ct);

    private IQueryable<ProductReview> Of(Goods goods) =>
        db.Set<ProductReview>().Where(r => r.ProductId == goods.Line.ProductId && r.Mobile == goods.Mobile);

    private Task<bool> IsOfOrderAsync(ProductReview review, Goods goods, CancellationToken ct) =>
        db.Set<OrderLine>().AnyAsync(l => l.Id == review.OrderLineId && l.OrderId == goods.Line.OrderId, ct);

    /// <param name="goods">What it is about.</param>
    /// <param name="change">Gets the review, or null when there is none; called again when somebody else was quicker.</param>
    /// <param name="ct">Cancels the operation.</param>
    private async Task<Result<bool>> ChangeAsync(Goods goods, Action<ProductReview?> change, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            db.ChangeTracker.Clear();
            var review = await Of(goods).SingleOrDefaultAsync(ct);
            if (review is not null && !await IsOfOrderAsync(review, goods, ct))
            {
                return Result.Failure<bool>(ShopErrors.ReviewExists);
            }

            var wasShown = review?.Status == ReviewStatus.Approved;
            change(review);
            if (!db.ChangeTracker.HasChanges())
            {
                return Result.Success(false);
            }

            if (wasShown)
            {
                cache.Publish(CacheTags.Pages);
            }

            try
            {
                await db.SaveChangesAsync(ct);
                return Result.Success(wasShown);
            }
            catch (DbUpdateException) when (attempt < MaxAttempts)
            {
                // The same form twice, or the staff decided just now. What the buyer wants comes after that.
            }
        }
    }

    private sealed record Goods(OrderLine Line, string Mobile, string FullName);
}
