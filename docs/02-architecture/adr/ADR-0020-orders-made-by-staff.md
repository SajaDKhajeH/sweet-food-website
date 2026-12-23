# ADR-0020: The Staff Writes Down Orders and Their Payment

- Status: Accepted
- Date: 2026-12-23
- Amends: [ADR-0015](ADR-0015-shop-vertical-and-online-payment.md) (an order becomes `Paid` only through the payment gateway).

## Context
A fabric seller also sells on the phone and over the counter. Those sales are missing in the stock, so the site sells what is gone, and in every report. Their money comes by card transfer, by a card terminal or in cash, and no gateway can confirm it. On 2026-12-23 the product owner asked for the features of [CMS-PRODUCT-REVIEW](../../07-project-management/CMS-PRODUCT-REVIEW.md) (CF-05, D-01) and left the choices to the implementation.

## Decision
1. **An order has a source:** `Site`, `Phone` or `InStore`. It never changes.
2. **Only an order of the staff can be paid by hand.** An order of the site is paid by the gateway and by nothing else, also after a payment without a clear answer: the staff can note what the panel of the gateway says about it, and that note pays nothing.
3. **A payment by hand** is an `OrderPayment` that is `Succeeded` from the start, with the way of payment (`CardToCard`, `PosTerminal`, `Cash`) in the place of the gateway. The rule of one successful payment per order, refunds and reports hold for it without exceptions.
4. **Who:** owner and editor, like the other steps of an order. Another price than that of the product needs the owner, like a refund. Everything is in the history of the order and in the audit log, with the name.
5. **An order in the shop** is paid and delivered at once and may have no name, number or address. **An order on the phone** has all fields of the checkout; without a payment it keeps its stock for 1, 3 or 7 days, and its buyer can pay by the link of the order page too.
6. **The rules of the goods** (stock, whole pieces, rounding) are those of the checkout, and so is the code that takes the stock. The minimum and the step are for buyers who cannot ask; the staff cuts what it wants.

## Consequences
- (+) One stock and one set of numbers for all sales.
- (−) Somebody of the staff can write down a payment that never came. The site cannot know; the payments report lists them apart from those of the gateway, so that they can be compared with the bank.
- (−) `Paid` no longer means "the gateway said so". Whoever needs that looks at `OrderPayment.Gateway`.

## Rejected
- **Marking an order of the site as paid by hand:** a forged receipt would be enough to get the goods, and a payment that the gateway confirms later would come on top.
- **A separate table for sales in the shop:** every report and the stock would have to know both.
