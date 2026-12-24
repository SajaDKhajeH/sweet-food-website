using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Persistence;

namespace Orak.Modules.Shop.Discounts;

/// <summary>
/// Puts the discount of the whole order on a cart: the code or the best one that comes by itself, whichever takes off
/// more (R-02).
/// </summary>
public sealed class CartPricer(OrakDbContext db, DiscountReader discounts, TimeProvider clock)
{
    /// <param name="lines">From <see cref="ShopCartReader"/>.</param>
    /// <param name="code">As the buyer typed it; null or empty for none.</param>
    /// <param name="buyer">Who is signed in; null for a guest, whose number is checked with the order.</param>
    /// <param name="ct">Cancels the operation.</param>
    public async Task<CartPrice> PriceAsync(
        IReadOnlyList<ShopCartLine> lines, string? code, SignedInBuyer? buyer, CancellationToken ct)
    {
        var rules = (await discounts.LiveAsync(ct)).Where(r => r.Kind == DiscountKind.Cart).ToList();
        CartDiscount? best = null;
        foreach (var rule in rules)
        {
            var result = DiscountMath.ForOrder(rule, lines);
            if (result.AmountToman > (best?.AmountToman ?? 0))
            {
                best = new CartDiscount(rule.Id, rule.Name, null, result.AmountToman, result.Shares!);
            }
        }

        var (typed, byCode) = await ReadCodeAsync(lines, code, buyer, ct);
        if (byCode is not null)
        {
            if (byCode.AmountToman > (best?.AmountToman ?? 0))
            {
                best = byCode;
            }
            else
            {
                typed = typed! with { Problem = CodeProblem.CartIsBetter };
            }
        }

        var deposit = lines.Any(l => l.IsMadeToMeasure)
            ? await db.Set<ShopSettings>().Select(s => s.DepositPercent).SingleOrDefaultAsync(ct)
            : null;
        return new CartPrice(lines, best, typed, OfferOf(rules, lines, best?.AmountToman ?? 0), deposit);
    }

    /// <summary>
    /// Makes the others that want to use the same code wait until the commit and looks again whether this order may. Needs a
    /// transaction, and comes after the stock, so that two orders cannot block each other.
    /// </summary>
    /// <param name="discountId">Of the code.</param>
    /// <param name="mobile">Of the order.</param>
    /// <param name="buyer">Who is signed in; null for a guest.</param>
    /// <param name="ct">Cancels the operation.</param>
    internal async Task<CodeProblem> TakeAsync(Guid discountId, string mobile, SignedInBuyer? buyer, CancellationToken ct)
    {
        await db.Set<Discount>().Where(d => d.Id == discountId)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.IsActive, d => d.IsActive), ct);
        return await db.Set<Discount>().AsNoTracking().SingleOrDefaultAsync(d => d.Id == discountId, ct) is { } discount
            ? await CheckAsync(discount, mobile, buyer, ct)
            : CodeProblem.Unknown;
    }

    /// <summary>The orders that use up a code: also those that wait for their payment (R-16).</summary>
    internal static IQueryable<Order> Counting(IQueryable<Order> orders) =>
        orders.Where(o => o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.Expired);

    private async Task<(CartCode? Code, CartDiscount? Discount)> ReadCodeAsync(
        IReadOnlyList<ShopCartLine> lines, string? text, SignedInBuyer? buyer, CancellationToken ct)
    {
        var code = DiscountCode.Normalize(text);
        if (code.Length == 0)
        {
            return (null, null);
        }

        if (!DiscountCode.IsValid(code)
            || await db.Set<Discount>().AsNoTracking().Include(d => d.Targets).SingleOrDefaultAsync(d => d.Code == code, ct)
                is not { } discount)
        {
            return (new CartCode(code[..Math.Min(code.Length, DiscountCode.MaxLength)], CodeProblem.Unknown), null);
        }

        var isShipping = discount.ValueKind == DiscountValueKind.FreeShipping;
        if (await CheckAsync(discount, buyer?.Mobile, buyer, ct) is var problem && problem != CodeProblem.None)
        {
            return (new CartCode(code, problem, isShipping, Id: discount.Id), null);
        }

        var rule = DiscountRule.Of(discount);
        var result = DiscountMath.ForOrder(rule, lines);
        var typed = new CartCode(
            code, result.Problem, isShipping, rule.MinGoodsToman ?? 0, Math.Max(0, (rule.MinGoodsToman ?? 0) - result.GoodsToman), discount.Id);
        return result.Problem != CodeProblem.None || isShipping
            ? (typed, null)
            : (typed, new CartDiscount(discount.Id, discount.Name, code, result.AmountToman, result.Shares!));
    }

    /// <param name="discount">Of a code.</param>
    /// <param name="mobile">Of the order; null while it is not known, and then nothing about the buyer is checked.</param>
    /// <param name="buyer">Who is signed in.</param>
    /// <param name="ct">Cancels the operation.</param>
    private async Task<CodeProblem> CheckAsync(Discount discount, string? mobile, SignedInBuyer? buyer, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (!discount.IsActive || discount.StartsAt > now || discount.EndsAt <= now)
        {
            return CodeProblem.NotNow;
        }

        var orders = Counting(db.Set<Order>());
        if (discount.MaxUses is { } most && await orders.CountAsync(o => o.CodeDiscountId == discount.Id, ct) >= most)
        {
            return CodeProblem.UsedUp;
        }

        if (mobile is null)
        {
            return CodeProblem.None;
        }

        if (discount.BuyerMobile is { } only && only != mobile && only != buyer?.Mobile)
        {
            return CodeProblem.NotForBuyer;
        }

        var (buyerId, buyerMobile) = (buyer?.Id, buyer?.Mobile ?? mobile);
        var own = orders.Where(o => o.Mobile == mobile || o.Mobile == buyerMobile || (buyerId != null && o.BuyerId == buyerId));
        return (discount.IsFirstPurchaseOnly && await own.AnyAsync(ct))
            || (discount.MaxUsesPerBuyer is { } each && await own.CountAsync(o => o.CodeDiscountId == discount.Id, ct) >= each)
                ? CodeProblem.NotForBuyer
                : CodeProblem.None;
    }

    /// <returns>The nearest one that would take off more than the cart has now, from half of its amount on.</returns>
    private static CartOffer? OfferOf(IEnumerable<DiscountRule> rules, IReadOnlyList<ShopCartLine> lines, decimal nowToman) =>
        rules.Select(rule => (Rule: rule, Result: DiscountMath.ForOrder(rule, lines)))
            .Where(x => x.Result.Problem == CodeProblem.BelowMinimum && x.Result.GoodsToman * 2 >= x.Rule.MinGoodsToman)
            .Select(x => new CartOffer(
                x.Rule.MinGoodsToman!.Value - x.Result.GoodsToman,
                x.Rule.ValueKind == DiscountValueKind.Percent ? (int)x.Rule.Value : null,
                DiscountMath.AmountOf(x.Rule, x.Rule.MinGoodsToman.Value)))
            .Where(o => o.AmountToman > nowToman)
            .MinBy(o => o.MissingToman);
}
