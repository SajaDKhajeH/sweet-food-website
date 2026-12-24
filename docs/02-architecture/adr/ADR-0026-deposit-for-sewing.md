# ADR-0026: A Surcharge and a Deposit for What Is Sewn to Measure

- Status: Accepted
- Date: 2026-12-24
- Amends: [ADR-0025](ADR-0025-clothing-shop.md) (one price for all sizes and for sewing to measure) and [ADR-0020](ADR-0020-orders-made-by-staff.md) (an order of the site is paid by the gateway only).

## Context
A boutique that sews to the measures of a buyer asks for more than for the ready size, and usually for a part of the money first and the rest when the dress is ready. Until now the whole amount was paid at the checkout and could not differ. The product owner asked for both, with the deposit off until a shop switches it on and sets its own percentage. An order had one payment that counts, and `Paid` meant all of the money.

## Decision
1. **A surcharge on the product**, `ShopProduct.SewingExtraRial`, added to its price for the variant `*` before any discount. No second price list.
2. **A percentage in the shop settings**, `ShopSettings.DepositPercent`, 10 to 90, empty by default. It holds for the lines sewn to measure, after all discounts. Ready clothes and the shipping are always paid at once. A rest below 10,000 Toman is not worth a second payment, and everything is paid at once.
3. **The order carries what is still owed**, `Order.RestRial`, fixed at the checkout. A later change of the percentage changes no order. The first payment is the total less the rest; it makes the order `Paid`, as before. **There is no new status**: whether something is owed is a question beside the status, not a step of it.
4. **The rest is a second payment**, `OrderPayment.IsRest`, by the gateway from the page of the order at any time after the deposit, or noted by the staff, for orders of the site too: whoever fetches a dress pays for it there. It counts only when it is exactly what is owed at that moment, with one conditional UPDATE under the lock of the order. Anything else is money to give back, by the rule that a second payment always had.
5. **Goods do not leave with money owed by accident.** "Shipped" is refused while something is owed unless the staff says so on purpose.
6. **Cancelling** gives back everything by default. For an order with a line sewn to measure the owner may type less; the difference is `Order.KeptRial`, in the audit log and shown to the buyer. The payment made last goes back first.
7. **A return** makes the rest smaller first, and only then gives money back.
8. **The sale is counted once**, in full, on the day of the deposit, like any order. What is owed is a list of its own in the report of the payments.

## Consequences
- (+) Shops without the switch, and every shop that does not sell clothing, work as before: the rest is 0 in all their orders.
- (−) `Paid` now means "the first payment is there". Whatever ships or closes an order has to look at `RestRial` too.
- (−) The unique index "one payment that counts" becomes "one for the order and one for its rest".
- (−) The report of the sales is ahead of the money by what is owed. It says so beside the number.
- (−) Nobody is reminded by itself: the staff presses a button, at most once an hour.

## Rejected
- **A status `DepositPaid`:** every list, report, message and step would have to know it, for a fact that can be true in four statuses.
- **Two orders, one for each part:** two codes for one dress, and a cancellation of one of them would not reach the other.
- **A deposit for everything in the shop:** nobody asked for it, and ready clothes that are half paid would hold stock.
- **An absolute price for sewing instead of a surcharge:** it would have to be changed with every change of the price, and "all prices up by 10 percent" would forget it.
