# ADR-0015: Shop Vertical with Orders and Online Payment

- Status: Accepted (gateway selection pending Q-23)
- Date: 2026-12-22
- Supersedes: [ADR-0008](ADR-0008-requests-as-form-submissions.md) **for tenants with `Vertical = Shop` only**. ADR-0008 stays in force for Bakery and Cooking Teacher.
- Amends: [ADR-0013](ADR-0013-sms-notifications-and-otp.md) (order SMS to the buyer is allowed for Shop tenants).

## Context
On 2026-12-22 the product owner decided to build the online shop of a real fabric seller on ORAK, with online payment, and agreed a one-month window with that customer. ADR-0008 excludes cart, checkout, payment, stock and price calculation, and foresaw that "orders would be a new module". Fabric is sold by the metre, so quantities are not whole numbers. The public app has no sign-in and no auth cookies (ADR-0004), and one vertical per tenant stays (ADR-0006).

## Decision
1. **New vertical `Shop`** (enum value 3), module `Orak.Modules.Shop`, schema `shop`. It is a general small shop, not a fabric-only one: fabric attributes are optional product fields. Bakery and Cooking Teacher get no cart or payment.
2. **Orders are their own entities** (`Order`, `OrderLine`, `OrderPayment`), not `FormSubmission`s: money and stock need typed columns, constraints and their own status machine.
3. **Money** is whole Rial in `decimal(18,0)`; the UI shows Toman. **Quantity** is `decimal(9,2)` in the product's `SaleUnit` (`Metre` or `Piece`). Line total = unit price × quantity, rounded to whole Toman (10 Rial), midpoint away from zero. `double`/`float` are never used.
4. **The cart is a cookie** (`orak.cart`: variant ids and quantities, at most 30 lines), not a table. It carries no price. Every view and the checkout read prices, status and stock from the database.
5. **Guest checkout only.** No buyer accounts. An order is reached later through an unguessable link.
6. **Stock is reserved when the order is created**, in the same transaction, with one conditional update per line (`… WHERE StockQuantity >= @q`). An unpaid order releases it after 30 minutes.
7. **Each tenant uses its own merchant account.** Money goes from buyer to tenant through the tenant's gateway contract; ORAK never holds or forwards it. Credentials are stored encrypted with Data Protection, are write-only in the CMS and are never logged.
8. **`IPaymentGateway`** (`StartAsync`, `VerifyAsync`) lives in the Shop module with a fake for development and tests, and **one** adapter for the gateway chosen under Q-23. No plugin system for gateways.
9. **Only a server-to-server verification marks an order paid.** The return URL is untrusted: it identifies the payment and nothing else. Verification sends the amount stored with the payment. It is idempotent: a refresh, a second callback and the worker cannot pay an order twice.
10. **Unclear results are never guessed.** If verification times out, the payment stays `Pending` and a worker asks again. Before the worker expires an order, it verifies the payment. If money arrived for an order whose stock is gone, the payment is flagged `RequiresRefund` for the owner.
11. **Refunds are made outside ORAK** (gateway panel or bank) and recorded in the CMS. There is no refund API call in this release.

## Consequences
- (+) Bakery and Cooking Teacher keep their simple request flow; the MVP definition for them does not change.
- (+) No funds are held by the platform, which keeps it out of payment-facilitator obligations. The legal reading is still the owner's to confirm (Q-08).
- (+) The cookie cart needs no cleanup job and no visitor identity.
- (−) A new class of defects (money, stock races, lost callbacks). F-SHP-06 and F-SHP-08 list the concurrency and failure tests that must pass before a real gateway is switched on.
- (−) Every shop tenant needs its own gateway contract before it can sell online. Until then its shop runs in catalogue mode (`ShopSettings.IsOnlineOrderingEnabled = false`).
- (−) A cart does not follow the buyer to another device.
- Subscription billing (F-SUB-06) may reuse `IPaymentGateway` later; it moves to SharedKernel then, not now.

## Rejected
- **Orders as `FormSubmission` JSON:** no constraints on money or stock, not queryable.
- **One platform merchant account that pays tenants out:** ORAK would hold third-party money.
- **WooCommerce/nopCommerce for this customer:** the product owner considered both and chose ORAK. A ready-made shop remains the fallback at the first checkpoint ([ROADMAP](../../07-project-management/ROADMAP.md#shop-pilot-one-month-plan)).
