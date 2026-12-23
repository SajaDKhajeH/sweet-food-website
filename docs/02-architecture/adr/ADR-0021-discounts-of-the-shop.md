# ADR-0021: Discounts of the Shop

- Status: Accepted
- Date: 2026-12-23
- Amends: [ADR-0015](ADR-0015-shop-vertical-and-online-payment.md) (the total of an order is its goods and its shipping).

## Context
The shop could only sell cheaper by changing the price of a product: the buyer does not see that it is cheaper, and somebody has to change it back at the right hour. On 2026-12-23 the product owner asked for a complete system of discounts: codes, discounts for a period, and what else a shop like this needs, with the old price crossed out beside the new one. The kinds and rules are in [DISCOUNT-PRODUCT-PLAN](../../07-project-management/DISCOUNT-PRODUCT-PLAN.md).

## Decision
1. **One entity, `Discount`, with four kinds:** `ProductSale` and `Quantity` make the price of a line; `Cart` and `Code` take something off the order. They share the goods they are for, the period and the switch. The kind never changes.
2. **One calculator.** `DiscountMath` is pure and has no database. Lists, product page, cart, checkout, order by phone, preview of the panel and structured data get their numbers from it. The browser gets finished prices and has no rules of its own.
3. **Nothing is added up.** A line has its best discount, an order the better one of code and cart discount. The code and the cart discount leave out goods that have a discount already, unless the owner says otherwise.
4. **The price of now is computed, not stored.** The price of a product stays what the owner typed, so the price that is crossed out is always the real one, and a discount begins and ends by the clock without a job. A page tells the page cache the next moment at which a discount begins or ends.
5. **The order keeps what it got:** price before, price paid, share of the discount of the order in each line, code and name. `TotalRial = ItemsTotalRial - DiscountRial + ShippingPriceRial` is a CHECK of the database. Returns and reports use the net amount of a line.
6. **A use of a code is an order** that is neither cancelled nor expired. There is no counter that could be wrong. The checkout locks the row of the code after the stock is taken, and counts again under the lock.
7. **The code lives in a signed cookie** beside the cart, so that codes are tried only where the tries are counted.

## Consequences
- (+) Ending a discount, or changing it, never touches an order.
- (+) A discount with orders cannot be deleted, so its report stays true.
- (−) Sorting and filtering by price needs the discounts too: with a sale going on, a list reads the prices of all products of the shop that match and sorts them in memory. That is fine for some thousands.
- (−) A code is refused with a message that names no reason when it is about the buyer; the buyer has to ask the shop.
- (−) An order that is paid after it expired counts as a use again, also when the code was used up in between.

## Rejected
- **A field "price before" on the product:** anybody could type a price that never was, and somebody has to take it away on time.
- **A counter of uses on the code:** has to be corrected at each cancellation and expiry, and is wrong after the first mistake.
- **One generic engine of conditions and actions:** four kinds cover what a fabric shop needs, and an owner understands them.
