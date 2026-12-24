# ADR-0025: A Shop for Clothing

- Status: Accepted
- Date: 2026-12-24
- Amends: [ADR-0015](ADR-0015-shop-vertical-and-online-payment.md) (a variant is a colour) and [ADR-0024](ADR-0024-shops-with-and-without-fabric.md) §1 and §6 (two kinds of shop).

## Context
The product owner asked for a site for a clothing boutique, "exactly like the one for fabric", chosen in the panel of the platform, with what belongs to such a shop in the panel of its owner, found by our own research. Three things came out of that which the shop module did not know: clothes come in sizes, buyers send most of them back because the size was wrong, and Iranian boutiques sew to the measures of the buyer as well.

## Decision
1. **A third kind of shop**, by the pattern of ADR-0024: `Vertical.ClothingShop = 6` with `VerticalModule.Shop` and `VerticalModule.Clothing`. The code stays in `Orak.Modules.Shop`. Existing shops get no size, no chart and no new field, in the panel or on the site.
2. **A variant is a colour in a size.** `ShopProductVariant` and the snapshot in `OrderLine` get `SizeName`, empty for everything that has no sizes. Cart, checkout, stock, returns and reports keep working with the id of the variant, so nothing about money or stock is new.
3. **Sewing to measure is one more size**, stored as `*`. Its stock is the number of orders the shop still takes. So the limit, the reservation and the way back after a cancellation are those of any other variant.
4. **The measures of the buyer belong to the line of the order**, like its price: read by the server at the checkout, never changed later.
5. **A size chart is a row with JSON**, as the length guide is. It is read and saved as a whole, and nothing searches in it.
6. **"Which size do I need?" is answered in the browser** from the table on the page. The measures of a visitor are sent nowhere until there is an order that needs them.
7. **The Super Admin is asked what the shop sells**: fabric, clothing or other goods.

## Consequences
- (+) One cart, one checkout, one way of payment for three kinds of shop.
- (−) The migration changes tables of all shops (new columns that may be empty, two indexes built again). Between the release and the migration no shop can sell, as with the discounts.
- (−) One price for all sizes and for sewing to measure.
- (−) One set of measures for a colour in an order: who wants two different ones orders twice.
- (−) Four texts or pictures instead of two where a shop for clothing says something else.

## Rejected
- **A table of sizes beside the colours:** two dimensions to keep in step for a stock that belongs to their combination anyway.
- **Free attributes ("size", "material", …) for all shops:** needs a form for making them, a filter for any of them and names nobody can count on; ADR-0012 asks not to build that before somebody needs it.
- **A form for sewing to measure without payment** (`FormSubmission`): the buyer would leave the way to the payment exactly where most of the money is.
