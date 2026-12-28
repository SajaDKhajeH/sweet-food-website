# ADR-0029: Reviews Only From Buyers, Looked At Before They Are Shown

- Status: Accepted
- Date: 2026-12-28

## Context
Shops get reviews of their products ([PRODUCT-REVIEWS-PLAN.md](../../07-project-management/PRODUCT-REVIEWS-PLAN.md)). It is the first text of visitors that a site shows to everybody. It has to be decided who may write, how that is proven without an account, when it is shown, and where the average of the stars comes from.

## Decision
1. **A review belongs to a line of an order**, and is possible once the goods arrived: the order is `Delivered`, or was `Shipped` at least 7 days ago. The proof is the link of the order (ADR-0015), as for paying or for private photos. Nobody has to sign in. Who is signed in (ADR-0019) is led to the link of their own order.
2. **One review for a product and mobile number**, by a unique index, however many orders there are. The number is that of the order, is stored for this rule only and is never shown.
3. **Nothing is shown before the staff has looked at it.** Whatever the buyer changes goes back to waiting. A decision of the staff carries the version it was made on, so that a text that was changed meanwhile is never published unseen.
4. **The staff publishes, refuses with one of a few reasons, or answers.** It cannot change a word of the buyer.
5. **Averages are computed, not stored.** One grouped query for the whole shop, answered by a covering index and kept as data of the pages (ADR-0022), serves every list. There is no counter that could differ from the reviews.
6. **Plain text only.** No HTML, no links made of addresses, no pictures in this release.

## Consequences
- (+) No reviews from strangers or competitors, no captcha, and every review can say what was bought.
- (+) Lists need one kept value however many products they show.
- (−) A new shop has no reviews for weeks.
- (−) The staff can refuse what is negative. The reasons and the count of refused ones make it visible, not impossible.
- (−) Whoever has the link of an order can change the review of its buyer; it waits for the staff again then.
- (−) The grouped query reads all shown reviews of a shop once after each change. Tens of thousands are fine; beyond that a stored sum is worth its price.

## Rejected
- **Anybody with a mobile number:** more reviews, but nobody could tell a buyer from a competitor, and each needs an SMS.
- **Columns with sum and count on the product:** every change of a review would write to a row that the panel and each sale lock, for a number that a small query gives.
- **Publishing first, looking later:** the shop answers for what stands on its site.
