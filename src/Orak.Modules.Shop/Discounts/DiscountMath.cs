using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;

namespace Orak.Modules.Shop.Discounts;

/// <summary>
/// The one place that computes discounts (ADR-0021), without a database. The rules are those of
/// DISCOUNT-PRODUCT-PLAN.md §4.
/// </summary>
internal static class DiscountMath
{
    /// <summary>In percent. Whatever is taken off, a tenth is left: the gateway takes no order that costs nothing (R-07).</summary>
    public const int Most = 90;

    /// <summary>The price of a product by quantity: at each step the best of its discounts (R-01).</summary>
    /// <param name="listToman">For one unit.</param>
    /// <param name="productId">The product.</param>
    /// <param name="categoryId">Its category.</param>
    /// <param name="unit">What it is sold by.</param>
    /// <param name="live">The discounts that count now, of any kind.</param>
    public static ProductPrice PriceOf(
        decimal listToman, Guid productId, Guid categoryId, SaleUnit unit, IEnumerable<DiscountRule> live)
    {
        var offers = new List<PriceStep>();
        foreach (var rule in live.Where(r => r.IsFor(productId, categoryId)))
        {
            if (rule.Kind == DiscountKind.ProductSale)
            {
                Offer(rule, from: 0, rule.ValueKind, rule.Value);
            }
            else if (rule.Kind == DiscountKind.Quantity && rule.SaleUnit == unit)
            {
                foreach (var (from, percent) in rule.Tiers)
                {
                    Offer(rule, from, DiscountValueKind.Percent, percent);
                }
            }
        }

        var steps = new List<PriceStep> { new(0, listToman, 0) };
        foreach (var offer in offers.OrderBy(o => o.From).ThenBy(o => o.Toman).ThenByDescending(o => o.EndsAt ?? DateTimeOffset.MaxValue))
        {
            if (offer.Toman >= steps[^1].Toman)
            {
                continue;
            }

            if (steps[^1].From == offer.From)
            {
                steps.RemoveAt(steps.Count - 1);
            }

            steps.Add(offer);
        }

        return new ProductPrice(listToman, steps);

        void Offer(DiscountRule rule, decimal from, DiscountValueKind kind, decimal value)
        {
            if (Reduced(listToman, kind, value) is { } price)
            {
                var percent = kind == DiscountValueKind.Percent ? (int)value : (int)decimal.Floor((listToman - price) * 100 / listToman);
                offers.Add(new PriceStep(from, price, percent, rule.Id, rule.EndsAt));
            }
        }
    }

    /// <summary>What a discount of the order takes off a cart, and the share of each line (R-04, R-05, R-07, R-09).</summary>
    /// <param name="rule">Of the kind <see cref="DiscountKind.Cart"/> or <see cref="DiscountKind.Code"/>.</param>
    /// <param name="lines">The cart, with the discounts of its lines.</param>
    public static OrderDiscountResult ForOrder(DiscountRule rule, IReadOnlyList<ShopCartLine> lines)
    {
        var fitting = lines.Select(l => rule.IsFor(l.ProductId, l.CategoryId)).ToList();
        var counted = lines.Select((l, i) => fitting[i] && (rule.IncludesDiscounted || !l.IsDiscounted) ? l.TotalToman : 0).ToList();
        var goods = counted.Sum();
        if (goods == 0)
        {
            return new OrderDiscountResult(fitting.Contains(true) ? CodeProblem.OnlyDiscounted : CodeProblem.NotForGoods);
        }

        if (goods < rule.MinGoodsToman)
        {
            return new OrderDiscountResult(CodeProblem.BelowMinimum, goods);
        }

        var amount = AmountOf(rule, goods);
        return new OrderDiscountResult(CodeProblem.None, goods, amount, Share(amount, goods, counted));
    }

    /// <returns>What it takes off goods for so much, in whole Toman.</returns>
    public static decimal AmountOf(DiscountRule rule, decimal goodsToman)
    {
        var amount = rule.ValueKind switch
        {
            DiscountValueKind.Percent => goodsToman * rule.Value / 100,
            DiscountValueKind.Amount => rule.Value,
            _ => 0,
        };
        return decimal.Floor(Math.Min(Math.Min(amount, rule.MaxAmountToman ?? amount), goodsToman * Most / 100));
    }

    /// <returns>The new price of a unit; null when the discount does not fit the price.</returns>
    internal static decimal? Reduced(decimal listToman, DiscountValueKind kind, decimal value)
    {
        var price = kind == DiscountValueKind.Percent ? listToman * (100 - value) / 100 : listToman - value;
        if (price < listToman * (100 - Most) / 100)
        {
            return null;
        }

        // Down, so that nobody gets less than what is written (R-08).
        var step = price switch
        {
            >= 50_000 => 1000,
            >= 5_000 => 100,
            _ => 1,
        };
        price = decimal.Floor(price / step) * step;
        return price > 0 && price < listToman ? price : null;
    }

    /// <summary>In whole Toman; what rounding leaves goes to those that lost the most by it.</summary>
    private static IReadOnlyList<decimal> Share(decimal amount, decimal goods, IReadOnlyList<decimal> counted)
    {
        var exact = counted.Select(c => amount * c / goods).ToList();
        var shares = exact.Select(decimal.Floor).ToList();
        var left = (int)(amount - shares.Sum());
        foreach (var i in Enumerable.Range(0, shares.Count).OrderByDescending(i => exact[i] - shares[i]).ThenBy(i => i).Take(left))
        {
            shares[i]++;
        }

        return shares;
    }
}
