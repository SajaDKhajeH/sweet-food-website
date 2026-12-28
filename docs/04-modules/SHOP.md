# Module: Shop

> **Project:** `Orak.Modules.Shop` · **Schema:** `shop` · **Enabled when:** `Tenant.Vertical` is `FabricShop`, `GeneralShop` or `ClothingShop` (§1.1). Decisions: [ADR-0015](../02-architecture/adr/ADR-0015-shop-vertical-and-online-payment.md), [ADR-0019](../02-architecture/adr/ADR-0019-buyer-sign-in.md), [ADR-0020](../02-architecture/adr/ADR-0020-orders-made-by-staff.md), [ADR-0021](../02-architecture/adr/ADR-0021-discounts-of-the-shop.md), [ADR-0024](../02-architecture/adr/ADR-0024-shops-with-and-without-fabric.md), [ADR-0025](../02-architecture/adr/ADR-0025-clothing-shop.md). Entities: [DOMAIN-MODEL.md](../02-architecture/DOMAIN-MODEL.md) §3.8. Acceptance criteria: `F-SHP-*` in [FEATURES.md](../07-project-management/FEATURES.md). First customer: a fabric seller.

## 1. Scope

| Capability | Implementation |
|---|---|
| Catalogue | `ShopCategory`, `ShopProduct`, `ShopProductVariant` (colour), `ShopProductImage` |
| Sale by the metre | `SaleUnit`, `MinQuantity`, `QuantityStep`, decimal stock |
| Cart and guest checkout | cart cookie, `Order`, `OrderLine` |
| Buyer sign-in, own orders, saved addresses | `Buyer`, `BuyerSession`, `BuyerAddress`; optional, guests buy as before |
| Favourites, with or without signing in | cookie of a guest, `BuyerFavorite` ([ADR-0030](../02-architecture/adr/ADR-0030-favourites-of-visitors.md)) |
| Discounts: sale, price by length, amount of the purchase, code | `Discount`, `DiscountTier`, `DiscountTarget` |
| Online payment | `IPaymentGateway`, `OrderPayment`, reconciliation worker |
| Shipping | `ShippingMethod` with a flat price, free from an amount if wanted, or "paid on delivery to the carrier" (Q-24) |
| Order handling | CMS order list, statuses, tracking code, refund record, history, returns, orders made by the staff |
| Clothing: sizes, size charts, sewing to measure, worn together | `SizeName` of a variant, `SizeChart`, `ShopProductMatch` (§12) |
| Clothing: stages of the sewing, with private photos | `SewingStep`, `SewingPhoto` (§12.7) |
| Reviews of buyers | `ProductReview` (§13) |
| Reports | sales, payments, stock, discounts (§11) |
| Text pages | `StorePage` (about, contact, terms, returns, privacy, buying guides) |

### 1.1 Three kinds of shop

The Super Admin chooses the kind when the site is made (F-PLT-15, F-PLT-17, [ADR-0024](../02-architecture/adr/ADR-0024-shops-with-and-without-fabric.md)); it does not change later. Everything in this document holds for all of them, except for this and for what §12 says about a `ClothingShop`, which is otherwise like a `GeneralShop`:

| | `FabricShop` | `GeneralShop` |
|---|---|---|
| Unit of sale | metre or piece | piece only; the form does not ask, the services refuse the metre (products and discounts for a quantity) |
| Width of a product | field and line on the site | no field; a width that is sent is dropped |
| Tape measure, "how much do I need?", `/shop/length-guide` | yes | none, 404 |
| Reports and Excel | metres and pieces | pieces |
| Examples in texts, help, pictures of the help, starter page of returns | with fabric | with other goods |
| Composition, use, care, colours, filters by them | yes | yes, all optional |

A new text or page of the shop that names fabric, metres or a width needs its counterpart: `L["….General"]` beside `L["…"]` with `CmsRoutes.HasFabric`, `withoutFabric` in a help topic, `introWithoutFabric` in `Help/index.json`, a picture `<name>-general` ([tools/panel-help](../../tools/panel-help/README.md)). Where a shop for clothing says it better or does it otherwise there is a third one, `.Clothing`, `forClothing`, `introForClothing`, `-clothing`; without it that shop shows the general one. On the site everything about length depends on `SaleUnit.Metre`, which a general shop cannot have.

## 2. Public routes

| Route | Content | Index |
|---|---|---|
| `/` | hero (text and image from `ShopSettings`), categories, featured products, three steps, what the shop offers, newest products, guides, contact | yes |
| `/shop` | all products, 24 per page, sort by newest or price, search and filters | yes, without a search or filter |
| `/shop?sale=1` | products on sale; in the menu while there is a sale | no |
| `/shop/c/{slug}` | category text, products, paging, filters | yes, without a filter |
| `/shop/p/{slug}` | gallery, colour choice, price per metre, quantity with step, live total, availability, fabric attributes, related products | yes |
| `/shop/p/{slug}/alert`, `/shop/v/{variant id}` | clothing only: leave a number for a sold-out size, and the short address of the message (§12.6) | no |
| `/shop/p/{slug}/reviews` | all published reviews of the product, 10 per page; `?stars=1` to `5`, `?page=n` (§13) | no |
| `/shop/p/{slug}/review` | leads a signed-in buyer to the form of an order of theirs; others sign in first (§13) | `noindex` |
| `/p/{slug}` | `StorePage` | yes |
| `/cart` | lines, quantities, discount code, discounts, subtotal; always with the price and stock of now | `noindex` |
| `/checkout` | name, mobile, province, city, address, postal code, shipping method, note, acceptance of terms | `noindex` |
| `/checkout/return`, `/checkout/return/{reference}` | gateway return (GET or POST); verifies, then redirects to the order page | `noindex` |
| `/order/{accessToken}` | order status, lines, tracking code; retry payment while `PendingPayment`, the rest after a deposit (§12.5) | `noindex` |
| `/order/{accessToken}/photo/{id}/{variant}` | a photo of a garment of this order while it is sewn (§12.7) | `noindex` |
| `/order/{accessToken}/review/{line}` | review what arrived with this order, change it, delete it (§13) | `noindex` |
| `/account/login`, `/account/code` | mobile number, then the code | `noindex` |
| `/account` | own orders, 10 per page, newest first; `?show=open`, `delivered` or `ended`; sign out | `noindex` |
| `/account/addresses`, `/new`, `/{id}` | saved addresses, at most 10; which one the next purchase starts with | `noindex` |
| `/favorites` | the products this visitor has kept, newest first, at most 100; `?handler=State` answers the script with their ids | `noindex` |

As built (F-SHP-03): lists take `?sort=price` or `?sort=price-desc` and `?page=n`; a page that does not exist is 404. A category is ordered by the products' `SortOrder`, `/shop` by newest. A colour has an address, `/shop/p/{slug}?color={variant id}`, that puts its picture first and says whether it is sold out. "Sold out" means that less than `MinQuantity` is left. A home page without products still says "coming soon".

As built (F-SHP-15): the search box in the header leads to `/shop?q=…`, and a form above each list adds `category` (slug, `/shop` only), `usage`, `color` and `material` (each may be repeated: one of them is enough), `min` and `max` in Toman, and `available=1`. They all have to be true together; with a colour, "in stock" means in that colour.
- Every word of a search has to be in the product, in any order; where, see F-SHP-18 below. `SearchText` in SharedKernel removes the differences of spelling (ي/ی, ك/ک, آ/ا, ئ/ی, ة/ه, half-space, space, hyphen, tatweel, digits, capitals); the query does the same to the column of the name, so nothing extra is stored. Such a query reads all products of the tenant, which is fine for some thousands.
- Colours and materials are what the staff typed: two spellings of one colour are one choice, and `FabricMaterials` reads the materials out of a composition such as "80٪ پنبه، 20٪ پلی‌استر". A part of more than 40 characters is not offered. A typing mistake makes a choice of its own.
- A filtered list is `noindex`, has no canonical address and is not in the sitemap. An unknown category is 404; an unknown colour or material finds nothing. A price that is not a number is ignored with a message; two prices the wrong way round are swapped.

As built (F-SHP-18), finding a product:
- **Search** looks in the name, the composition, the text about the use, the name of the category and the names of the active colours. Each word may be in another one of them. Products with all words in the name come first, then the newest. Only the name is compared by the database; the other texts are few, are read once for the form anyway, and are compared in memory.
- **Use.** `FabricUsages` splits "مانتو، شومیز، پرده" at commas, slashes and line ends, not at "و". A part of more than 30 characters is not offered. The home page asks "for what?" with up to eight uses that at least two available products have, when there are three or more.
- **Colours** are offered as twelve families (`ColorFamily`), found from the colour code (`ColorFamilies`), so the greens of all fabrics are one choice, `color=green`. A colour without a code stands under its own name, and a name is still understood in the address. A border case may land in the family next to the one a person would say.
- **Materials** come only from products sold by the metre; the filter itself also finds pieces.
- The form shows the eight choices that most products have, and the rest in `<details>`, open when one of them is ticked.
- What is active stands above the list, each with a link that takes it away. The number of products is always there. The order without a choice is called by what it is: newest, chosen by the shop (category) or best match (search).
- **Nothing found** says so and leads on: to fewer filters, to the categories and to the phone and messengers.

As built (F-SHP-04): the cart cookie `orak.cart` holds `{variant id}-{quantity}` lines, lasts 30 days and is `HttpOnly`. A line that cannot be bought as it is (stock, step) stays with the reason and is left out of the subtotal; one that is no longer for sale is taken out, and the page says so. The old price is not in the cookie, so the cart shows the new one without naming the change; the checkout asks for confirmation (§3.4). Adding a colour again adds to its quantity. The cart opens only with `IsOnlineOrderingEnabled`.

As built (F-SHP-16), the way from a product to its paid order:
- **Quantity.** One partial, `_QuantityField`, serves the product page and each line of the cart. A quantity off the step is answered with the nearest ones that can be bought (`SaleQuantity.Nearest`), never rounded, and has no total. The script `js/quantity.js` checks the same rules with texts the server gives it, shows the totals and has the buttons − and +; the server decides again.
- **Length of a fabric** (F-SHP-42 to F-SHP-44, design in [METRE-PICKER.md](../03-design/METRE-PICKER.md)). For `SaleUnit.Metre` the field of the product page has the tape measure of `js/tape.js` below it; `js/quantity.js` owns the number, and the tape goes to its end before the form is sent, so no length in between is ordered. `SaleQuantity.TryParse` also takes one slash as the decimal point and the unit at the end; every quantity of the shop and the CMS is read by it, prices are not. The guide `_LengthGuide` with `js/length-guide.js` only suggests: it writes into the field, which is checked as ever. Its numbers come from `LengthGuideReader`; `FabricPurpose` finds in `UsageText` what the fabric is for, with the words of `Public.Guide.*Words`.
- **Colours.** With online ordering the colours are buttons of the quantity's form, sent by `GET` to the product, so the typed quantity goes along; the script opens the new page at the same place and leaves the quantity out of the address unless one was typed, so that the page cache can answer. In a catalogue they are links.
- **Cart.** "Go to the checkout" sends the form of the quantities: they are saved first, and the checkout sends a cart that cannot be bought back to the cart, which goes to the wrong line. `?added={variant id}` names the line that was just added. The shipping line shows the lowest price of the active methods that are not paid to the carrier.
- **Phone.** While the button of the product page is out of sight, a bar at the bottom shows the total and the same button. It needs the script.
- **Questions.** With online ordering too the product page shows phone and messengers, also when it is sold out.
- **Checkout.** The total is there from the start, "plus shipping" until a method is chosen. The province is chosen from a list of 31 (`Public.Checkout.Provinces`); the server still takes any text up to 100 characters, as it does for the city. After an error the page goes to the first wrong field.
- **Order page.** A paid order says so, with its code. The statuses are shown as steps; a cancelled or expired order and a sale over the counter have none. The rest is told below, with the account. SMS is mentioned only when a real provider is set and the shop has a primary domain.

As built (F-SHP-45 to F-SHP-47), discounts. Rules: [DISCOUNT-PRODUCT-PLAN.md](../07-project-management/DISCOUNT-PRODUCT-PLAN.md) §4; look: [DISCOUNTS.md](../03-design/DISCOUNTS.md); how it is made: ADR-0021.
- **Price.** `ProductPrice` has the price of the product and its steps by quantity; `_Price` shows it everywhere. `?sort=price`, `min` and `max` go by the price of now. `/shop?sale=1` alone may come from the page cache, other filters may not.
- **Time.** The layout tells the page cache when the next discount begins or ends (`PageCachePolicy.KeepUntil`), so a page changes at that moment.
- **Code.** The field is there only while the shop has a code that runs. One that cannot count for this cart yet stays and says what is missing; a wrong one is forgotten. The cookie `orak.code` is signed for the tenant, lasts 7 days and goes with the order. Typing one at the checkout keeps the form; one that was typed without pressing the button is applied first, and the buyer sees the new amount before the order.
- **Buyer.** Limits for one buyer, the first purchase and a code for one number are checked with the number of the order, and earlier for somebody who is signed in.
- **Script.** `js/cart.js` saves a changed quantity and replaces the sums by those of the server; `js/quantity.js` finds the step of the price in the list the page has; `js/sale.js` counts down the last 24 hours. Without them everything works with the buttons.
- **Without its migration** the shop shows no discounts, but an order cannot be placed or read: apply the migration right after the release.

As built (F-SHP-17), the look of the shop (tokens and components in [DESIGN-SYSTEM.md](../03-design/DESIGN-SYSTEM.md) §2):
- **Header.** All published categories: a bar on a wide screen, a menu in `<details>` on a phone. The cart is a drawing with the number of lines.
- **Home page.** Products that can be bought only, and none twice. Each list has at most 8 and fills whole rows of four; what the last row lacks waits until there are enough, and a featured product that found no place may appear among the newest. A list of fewer than four is shown as it is. A shop with sold-out products only shows its categories and contact; "coming soon" is for a shop without any product.
- **Footer** (F-SHP-41, partial `_Footer`). Name, tagline and trust badge; then titled columns for shopping (all products and the first 6 categories), the published pages with "my orders", and contact with the icons of the social networks (F-CNT-18). A column is there only when the shop has something for it. The last line has the copyright and the text of the platform (F-PLT-14); its link is `nofollow`, because the same line stands on many sites.
- **Promises.** The strip on the home page says only what is true of this shop now: the names of the active shipping methods and online payment (with online ordering), the page `returns` (when published) and the trust badge (when there is one). "Three steps" needs online ordering. Changing a shipping method therefore tells the page cache.
- **Guides** are the published pages of the footer that are not in the starter content (§8).
- **Product card.** Five colours at most, those with a colour code first in the order of the staff, and the number of the rest; read in the query of the products. A sold-out product stays in the lists with a label on its picture.
- **Product page.** Picture, name, price, colour, quantity, button, shipping and returns in one line, short text, facts, questions, description, related products. Each picture is a link to its largest size; `js/gallery.js` opens it in place, first whole and then in its real size, and the small pictures move the large one. Without the script the links do both.
- **Images.** A phone gets the `md` size of a wide picture and `thumb` for a card (`ImagePlace`), because a browser goes by the pixels of the screen and would take one size more.
- **Tab.** `/icon.svg` draws the first letter of the name in the colour of the site; a logo that is about square takes its place. The icons of the installed site follow the same rule ([SEO-PWA.md](SEO-PWA.md) §2.1).

As built (F-SHP-19, F-SHP-20), the account of the buyer (security: [SECURITY.md](../02-architecture/SECURITY.md) §2a):
- **One form for sign-in and sign-up.** The number, then the code. The first time makes the account; nobody is asked for a name or password. The page of the code has an address of its own, so it survives a look at the SMS; it names the number, offers to change it, and sends a complete code by itself (`js/login.js`). Another code is offered when the two minutes are over.
- **Guests lose nothing.** The checkout tells them in one line that signing in saves typing, and the sign-in that starts there leads back, with "go on without signing in" beside it.
- **Orders**: those made while signed in and those with the buyer's number as recipient, also from before the first sign-in. An unpaid one has a button that leads to its page, never straight to the gateway. `/order/{accessToken}` stays the page of an order, for whoever has the link.
- **Addresses.** The first sign-in takes over the address of the last paid order with that number. The checkout offers the saved ones as a choice, the one used last first and chosen, so a second order needs a shipping method and the consent only. "Another address" opens the fields, and a tick keeps what is typed. Equal addresses are kept once, also from the form of the account (changing one until it equals another is left alone). An order has its own copy, so a changed or deleted address alters no order; the pages say so.
- **What an order says** (F-SHP-38, F-SHP-39; design: [ACCOUNT-UX-PLAN.md](../07-project-management/ACCOUNT-UX-PLAN.md)). One sentence below the status (`OrderStateText`), the same in the list and on the page: until when to pay, that it is in the queue, when it was sent, delivered or cancelled. A payment time that is over while the gateway has not answered says "do not pay again". Money that goes back stands with its amount, for payments and returns together. The times come from the history of the order; an old order without them has the sentence without a date.
- **What was bought.** Up to four pictures in the list and one for each line, those of today, also of products that are no longer for sale. A line leads to the product in its colour only while visitors can open it.
- **Parts of the list.** With more than three orders: all, open, delivered, ended. "Open" has everything that still waits for goods, a payment or money that goes back, so an order that was cancelled and not refunded is in two parts.
- **Tracking code.** With a button that copies it. A code of 24 digits gets a link to the page of the Post, where the buyer pastes it; the shipping method is free text and does not name the carrier.
- **Help.** The page of an order names the ways to reach the shop, with a sentence for its status; a delivered one leads to the page `returns` too. A buyer cannot cancel or correct an order alone.
- **The next address.** The first of the list is the one the checkout chooses; a new one takes that place, and a button gives it to another.
- **Header.** "My account" beside the cart, with online ordering only. It is the same for everybody, because the page cache keeps the header.
- **Leaving.** "Sign out" ends this browser; "sign out on all devices" under the orders ends every session of the buyer in this shop.
- **Code on the page.** With the switch in the shop settings the code stands on the page of the code and no SMS is sent. The switch exists only on a test site: outside Production, with the fake gateway or the sandbox.

As built (F-SHP-80 to F-SHP-82), the favourites (rules and choices: [FAVORITES-PRODUCT-PLAN.md](../07-project-management/FAVORITES-PRODUCT-PLAN.md), look: [FAVORITES.md](../03-design/FAVORITES.md)):
- **For everybody.** A heart on each card and a button on the page of a product, in every kind of shop, also in a catalogue without online ordering. A guest needs no account: the list is in the cookie `orak.favorites`, for 180 days since the last change.
- **In the account.** The first page of the favourites that is asked for after the sign-in moves the list of the guest there, without doubles. What does not fit any more is dropped, the oldest first. From then on it is the same on every device, and signing out leaves nothing in the browser.
- **Products, not colours or prices.** The list shows the price, the discount and the stock of now. A product that is sold out stays; one that is not published is only counted ("not in the shop at the moment") and comes back with it. A full list first forgets those, then refuses.
- **Hearts are filled by the script.** The pages come from the page cache and are the same for everybody, so `js/favorites.js` asks `/favorites?handler=State`, and only when the readable cookie `orak.favorites-count` says that there is something to ask for. Without the script a press adds the product and leads to the list.

All pages work without JavaScript; the scripts (`js/quantity.js`, `js/tape.js`, `js/length-guide.js`, `js/gallery.js`, `js/checkout.js`, `js/cart.js`, `js/sale.js`, `js/copy.js`, `js/install.js`, `js/login.js`, `js/favorites.js`) only add to them. `/cart`, `/checkout`, `/order`, `/account` and `/favorites` are sent `Cache-Control: no-store`.

As built (F-PUB-04): the home page, `/shop`, categories, products, `/p/{slug}` and the sitemap come from the page cache ([ARCHITECTURE.md](../02-architecture/ARCHITECTURE.md) §5).
- A change in the panel shows within about 2 seconds, 5 at most. An order or a payment on the site itself shows at once.
- Searches and filtered lists are made for each request; there is no end to them. The same goes for a product page with a typed quantity.
- The header shows the number of lines in the cart. That number is part of the key, so visitors with the same number share a page; a page shows nothing else of its visitor.
- Searches, filters and all other pages get the menu, the filters, the discounts to show and the text pages from the kept data (F-PUB-07). It is forgotten at the same changes.
- Cart, checkout, order, account, payment and every `POST` never touch the page cache. The price and the stock that count are read there, from the database. A page that is some seconds old can so never sell at an old price or sell what is gone.

## 3. Business rules

1. A product is public only when it and its category are `Published`. Every product has at least one variant; a product without colours has one unnamed variant.
2. The price belongs to the product (`UnitPriceRial`), the stock to the variant. Colours with different prices are separate products in this release.
3. A quantity is valid when it is ≥ `MinQuantity` and `(quantity − MinQuantity)` is a multiple of `QuantityStep`. `Piece` always uses whole numbers. Stock is always counted in the same unit.
4. The checkout recomputes everything from the database. If a price or availability changed, the order is not created: the buyer sees the change and confirms again.
5. `OrderLine` keeps a snapshot (product name, colour, unit, price before and after the discount, quantity, total, share of the discount of the order), so later catalogue edits never alter an order.
6. A product that appears in an order can be archived, never deleted.
7. While `IsOnlineOrderingEnabled` is false (no gateway yet), the shop is a catalogue: prices are shown, cart and checkout answer 404, and the product page shows call and messenger buttons.
   It can be switched on only with a stored merchant code, an active shipping method and the published pages `terms` and `returns` (by address), and none of them can be taken away while it is on.
   A discount is part of this: when it ends between the page and the button, the buyer sees the new amount first.
8. Displayed prices are final. ORAK does not calculate or list tax separately (Q-25).

## 4. Order and payment flow

As built (F-SHP-06): the page `/checkout` is `no-store`, works without JavaScript and carries its own signed form token (2 hours; tenant, kind of form, time and a random id). The id is stored as `Order.CheckoutId`, so a form sent twice leads to the same order. The form also sends back a fingerprint of the prices and quantities the buyer saw, shipping prices included; when it differs, the new prices are shown and the buyer sends the form again. Stock is taken with one conditional UPDATE per variant, in the order of their ids, so two buyers of the last stock cannot both get it and do not block each other. Saving a product locks its colours in the same sequence first. Whatever locks an order and its payment takes the order first. A checkout that the database ends in a deadlock is tried again. `/order/{accessToken}` shows the order to whoever has the link: `noindex`, `no-store`, only the host in `Referer`, the mobile number masked, and the token is left out of the request log.

```mermaid
stateDiagram-v2
  [*] --> PendingPayment: checkout, stock reserved
  PendingPayment --> Paid: payment verified
  PendingPayment --> Expired: 30 min, payment verified as not made
  PendingPayment --> Cancelled: owner
  Expired --> Paid: late payment verified and stock still available
  [*] --> Paid: order on the phone, already paid
  [*] --> Delivered: sale in the shop
  Paid --> Preparing
  Preparing --> Shipped: tracking code, or said to have none
  Shipped --> Delivered
  Paid --> Cancelled: owner, refund recorded
  Preparing --> Cancelled: owner, refund recorded
```

1. `POST /checkout`: Origin check, signed form token, rate limit, validation. A mobile number can have 3 unpaid orders that hold stock, an address 10; the next one is refused until one of them is paid or has ended ([SECURITY.md](../02-architecture/SECURITY.md) §6). Orders of the staff do not count. One transaction creates the `Order` and its lines and reserves stock.
2. After the commit, `StartAsync` asks the gateway for a payment, once and without a retry; its reference is stored on an `OrderPayment`, then the buyer is redirected. If the gateway does not answer, the order stays and the order page offers "retry".
3. `/checkout/return`: finds the `OrderPayment` by gateway reference **within the resolved tenant**, calls `VerifyAsync` with the stored amount, and in one transaction sets the payment `Succeeded` and the order `Paid`, and queues the SMS messages (F-SHP-10). "Not paid" leaves the payment `Pending`, because the buyer can go back to the page of the gateway and still pay. A unique index on `(TenantId, GatewayReference)` and a conditional status update make repeats harmless.
4. `PaymentReconciliationWorker` (CMS app, every minute) asks about the payments that are due (`OrderPayment.NextCheckAt`), then expires orders past `ReservedUntil` and returns their stock. An order with a `Pending` payment does not expire, so a second try shortly before the end keeps the stock a little longer.
   - The first question comes 2 minutes after the start, then less and less often: after a fifth of the age of the payment, at least 1 minute and at most 1 hour, and in any case at 30 minutes.
   - Not paid after 30 minutes is `Failed`. It is asked about about six times more, at 1, 2, 4, 8, 16 and 32 hours, because a buyer can pay late and never come back. A `Failed` payment that turns out to be paid is accepted: the order is paid when its stock is still there, else the money is marked `RequiresRefund`.
   - A gateway without a clear answer keeps the stock for 24 hours. Then the payment is given up (`Failed`, an error in the log and `OrderPayment.GivenUp` in the audit log), so that the goods can be sold again. The order then waits in the panel under "payment unclear", with the reference of the gateway, until the owner has looked it up there and noted the result. The note pays nothing: with "ask the gateway again" a payment that did arrive is accepted by the same rules as a late one.
   - Four shops at a time, and after three questions in a row without an answer the rest of a shop waits for the next run: a gateway that hangs does not stop the others.
   - When our database fails after the gateway said yes, the buyer reads that the payment is being checked, and the worker finishes it.
5. One order can have several payment attempts, at most one that counts, and one more for the rest after a deposit (§12.5). Any other successful payment is flagged `RequiresRefund`.

Gateways (F-SHP-07): `Payments:Provider` is `None` (default; online ordering cannot be switched on), `Zarinpal`, or `Fake`, which shows a page of ours at `/checkout/fake-gateway` where one chooses how the payment ends. The apps do not start with `Fake` in Production. The fake keeps its payments in the memory of the public app: the CMS worker sees each of them as not paid. With the fake or the sandbox the checkout and the order page say that this is a test site, and so do the orders and the shop settings in the panel; the log says it at each start.

**Zarinpal** (Q-23) is the adapter of the real gateway, API version 4: `payment/request.json`, the page `StartPay/{authority}`, `payment/verify.json`. The merchant code of the shop settings is Zarinpal's merchant id. Amounts are sent with `currency = IRR`. Codes 100 and 101 are paid, -51 is not paid, and every other answer is `Unknown`: the order keeps its stock, the log has the code. `Payments:Sandbox = true` uses their test gateway and is refused in Production; its payments are stored as `ZarinpalSandbox`. Compared on 2026-12-22 with the text of [their manual](https://www.zarinpal.com/docs/paymentGateway/connectToGateway) and [error list](https://www.zarinpal.com/docs/paymentGateway/errorList). **Not tried yet:** a payment that is made, one that is cancelled and one that is left alone, in the sandbox, before launch. The one that was left alone must end with -51; with another code its order would keep the stock for a day.

What their rules mean for a shop: the domain of the shop must be the one registered for the merchant id (-14, -18), a payment is at most 100 million Toman (-41), and an account that is not fully approved is limited (-13, -16, -17). A refused start is logged as an error with its code:

| Code | Do |
|---|---|
| -9, -10 | Check the merchant id in the shop settings, and the IP address if the account at Zarinpal has one |
| -11, -15, -19 | The account is off or suspended: the owner of the shop calls Zarinpal |
| -13, -16, -17 | The owner completes the documents of the account |
| -14, -18 | Register the domain of the shop at Zarinpal |
| -12 | Too many tries in a short time; it passes, else call Zarinpal |

### 4.1 SnappPay and Digipay (F-SHP-64 to F-SHP-66)

Decisions: [ADR-0028](../02-architecture/adr/ADR-0028-instalment-gateways.md). A buyer can choose them beside the card at the checkout and on the page of the order, for the whole order, a deposit or the rest. The owner needs a contract with each company and stores its four codes (client id, client secret, user name, password) in the shop settings; a switch offers the method. Codes and switch are separate: a payment that began before the switch was turned off is still finished. `Payments:Provider = Zarinpal` brings both; `Payments:Sandbox = true` asks their test sides, whose payments are stored as `SnappPaySandbox` and `DigipaySandbox`.

| | SnappPay | Digipay |
|---|---|---|
| Address | `api.snapppay.ir`; the test side only with `Payments:SnappPaySandboxHost`, which SnappPay gives out | `api.mydigipay.com`, test `uat.mydigipay.info` |
| Start | `payment/v1/token` with the cart, the discount and the shipping | `tickets/business?type=11`: the buyer chooses instalments, credit, wallet or card there |
| Return | `state`; kept unless it says no | `result`, `type` and `trackingCode`; kept only when they can be asked about |
| Paid when | status, then `verify`, then `settle`, each only if it is still missing | `purchases/verify` answers 0 with our reference and our amount |
| Not paid | no return, or the status says reverted or cancelled | no return, or 9000, 9003, 9007 |
| Everything else | `Unknown`, asked again by the worker | the same |
| Not confirmed in time | goes back to the buyer after 30 minutes | goes back to the buyer |
| The shop gets its money | 1 to 2 days later, less their fee | after the delivery: for instalments and credit the worker sends `purchases/deliver` once the order is `Delivered`, every hour until it is accepted |

- A length of fabric is sent as one piece with the price of all of it, because their counts are whole numbers. Goods, less the discount, plus the shipping always make the total of the order; with a deposit SnappPay also hears what is paid elsewhere.
- **Money back:** in the panel of SnappPay or Digipay, never by a transfer to the buyer, who would go on paying instalments. The panel says so before a paid order is cancelled, on the form of a return, wherever a refund is noted, in the shop settings and in the help; the owner then notes it as before. For Digipay the order says next to its next step that the money comes after "delivered".
- Their own limits for an amount are not known to us. A start they refuse leaves the order, whose page offers another way to pay; the log has their code.
- **Not tried yet.** Both adapters follow published clients of other people (read on 2026-12-27), not the manuals of the companies, which could not be opened. Before the first real buyer, with an account of the shop: paid, cancelled and left alone; the connection cut before the return; an order in instalments that becomes `Delivered`. To check above all: whether SnappPay registers the address of the server, its `commissionType` (we send 100), and what Digipay answers when a payment is verified a second time.

### 4.2 Another gateway

An adapter implements `IPaymentGateway` and is listed in `ModuleRegistration`: amounts are in Rial, no answer is `null` or `Unknown` and never an exception. `ReferenceParameter` names the query value of the return address, or is null when the reference is the last part of its path. `ReadReturn` picks what the question needs out of the query or the form.

`OrderPayment.Status`: `Pending → Succeeded | Failed`. `RequiresRefund` is a flag with `RefundedAt`, `RefundReference` and `RefundNote`, filled in by the owner.

## 5. CMS screens

Products (one page with sections: basic, price and sale, colours and stock, images, details, SEO), Categories, Orders (filter by status and date, search by code or mobile, detail with status actions and refund record, printable packing slip), Shipping methods, Pages, Shop settings (hero, gateway credentials, online ordering switch, code of the buyer sign-in on the page, trust badge). Orders waiting for a refund are listed first with a badge.

Orders (F-SHP-09): the list opens with what waits for the shop: paid orders and refunds due, the refunds first. Tabs with counts show those that are being prepared, those that are shipped, and all; it also filters by status and by today, 7 or 30 days. The search takes a part of the code or a whole mobile number and always looks in all orders. An order moves one step at a time; two people cannot both move it. "Shipped" needs a tracking code, or the choice that this delivery has none (a courier). While the order is shipped, the code can be corrected or added, and the staff chooses whether the buyer gets a message with it. Cancelling is possible until it is shipped, returns the stock, and marks a paid payment `RequiresRefund`; a payment that arrives for a cancelled order is marked the same way. The owner makes the refund outside ORAK and then records its reference, which ends the "refund due" state for the staff and on the page of the buyer. `/shop/orders/{id}/slip` is the packing slip: addresses, the note of the buyer and goods without prices.

**The file of an order** (F-SHP-22 to F-SHP-25) shows, besides the order itself:
- *History*: every step, correction, refund and note, with the time and the name of whoever did it. Older orders got theirs from the audit log. The buyer sees the times of the steps only, never a name, a note or the reason of a cancellation. Cancelling asks for one of four reasons.
- *Payments*: also the attempts that failed or were given up (§4.4).
- *Messages*: waiting, sent or failed. One that failed can be sent again, five times at most. The list has a tab for orders with a failed message of the last 14 days.
- *Recipient*: name, number and address can be corrected until the parcel leaves; the amount and the shipping method stay. Another number gets the messages that were not sent yet, and whoever holds it sees the order in the account.

**Orders of the staff** (F-SHP-26, [ADR-0020](../02-architecture/adr/ADR-0020-orders-made-by-staff.md)), `/shop/orders/new`: up to 30 lines by the rules of the stock, but without the minimum and the step. In the shop: paid and delivered at once, name and number optional, no message. On the phone: the fields of the checkout, paid already or kept for 1, 3 or 7 days; the buyer gets the link of the order from the staff and can pay there, or the staff records the payment later, also after the order has expired, while the stock is still there. The owner gets no message about an order that the staff wrote down.

**Returns** (F-SHP-27), owner only, for an order that was paid and not cancelled: quantity and amount for each line, another amount such as the shipping, a reason, and for each line whether it goes back into the stock (not ticked, because a cut piece can rarely be sold again). All returns together never exceed what was bought and paid. The order keeps its status. An amount without a reference waits as "refund due". An order that is cancelled later gives back what is left.

**Quick change** (F-SHP-28): price and stock of a product from the list, by the same rules as the form. A changed price is in the audit log.

**Discounts** (F-SHP-48), owner only, `/shop/discounts`: a list with state, orders and sales; a new one starts with the choice of its kind. The form shows a real product with its new price before anything is stored, and warns from 50% on. "End now" ends one at once; one without orders can be deleted; "make one like this" opens a filled form. An order by phone starts with the price of the site, discount and steps included, and has no code (F-SHP-49).

**Many at once.**
- *Orders* (F-SHP-32): ticked orders start to be prepared together; those that cannot are named and the rest goes on. `/shop/orders/slips` prints up to 50 slips, one on each page. `/shop/orders/tracking` lists up to 100 orders that are being prepared, the oldest first; a code and Enter goes to the next one.
- *Prices* (F-SHP-33), owner only, `/shop/products/prices`: percent or amount, up or down, for a category or ticked products, rounded (to 1,000 Toman unless changed). The list of old and new prices comes first. If one of them changed since, nothing is changed and the list is made again.
- *Copy of a product* (F-SHP-33): the form opens with everything but the address and the stock, as a draft. Nothing is stored before it is saved.

**Low stock** (F-SHP-34): one limit in the shop settings, off until it is set, for metres and pieces alike. A product can have its own; 0 means never. A colour at or below the limit is "low", in the report of the stock and on the dashboard.

**Buyers** (F-SHP-35), owner only: a buyer is a mobile number, with or without an account. The address of the page names the last order, never the number, so that it does not end in the log. Only paid orders that were not cancelled count as purchases. The page of an order says to all staff how often the number bought before.

**Free shipping** (F-SHP-36): a method can be free from an amount of goods, not when the carrier is paid by the buyer. It holds for orders of the staff too. The cart names the method that needs the least more. A checkout page that was opened before the offer changed shows the new price and asks again.

**Excel** (F-SHP-31), owner only: `GET /shop/export/{file}` with the query of the page, at most the 10,000 newest orders. We write the file ourselves (`XlsxWriter`): text cells hold plain text and there are no formulas, so what a buyer typed is never run. Dates are Jalali text with Latin digits, amounts Toman. Each download is `Export.Downloaded` in the audit log.

The stock field of a colour stores the difference to the amount the user saw, so a sale made while the form is open is kept; if more is taken away than is left, saving is refused. Numbers may be typed with Persian digits, `٫` and `٬`. Two people cannot save over each other (`RowVersion`). Technical limits: 50 colours and 12 images per product, a price up to 1,000,000,000 Toman, quantities with two decimals.

Shop settings (`/shop/settings`) store one merchant code for the card gateway and four codes each for SnappPay and Digipay (§4.1), encrypted with a key that depends on the tenant; the page only says whether they are stored. The price of a shipping method is for the whole order, and 0 means free. Orders keep the name and price of the method, so a method can be deleted.

Permissions, to be added to the matrix in [SECURITY.md](../02-architecture/SECURITY.md) §3 with the feature that uses them: catalogue, pages and order status — owner and editor (delete: owner); shipping, shop settings, gateway credentials, cancel and refund record — owner.

## 6. SEO

Product pages emit `Product` with an `Offer` (`price`, `priceCurrency: IRR`, `availability`, `itemCondition`) and, for `Metre`, a `UnitPriceSpecification`; with published reviews also an `AggregateRating` and the reviews that stand on the page and have a name; `BreadcrumbList` on category and product pages; `Store` on the home page. Category pages carry their own text, and buying guides are `StorePage`s, because general words such as "خرید پارچه" are contested and specific ones (fabric type, use, city) are the realistic target. **A Google position cannot be promised**; the platform delivers what is technical (speed, markup, sitemap, clean URLs), and ranking also depends on content, links and time.

## 7. Trust badge (e-Namad)

The badge needs a link and an image served from the e-Namad host, which the CSP (SECURITY §5, §7) blocks. Only for Shop tenants with `ENamadId` set, the CSP `img-src` allows that one host, and the footer renders the badge from the validated id. The owner enters the id and code, never HTML. Built as a link to `https://trustseal.enamad.ir/?id=…&Code=…` with the image `/logo.aspx` of the same host; the CSP is widened only on pages that show it. **The exact markup and host are to be confirmed when the first tenant receives its code**: the site of e-Namad could not be reached from the build environment.

**Before the badge** e-Namad wants to see that the domain belongs to whoever asks for it (F-SHP-63). It gives a code, as a meta tag for the home page or as the name of a text file. The owner copies it as it is into the shop settings (`ENamadProof`; the tag and the file name are cut down to the code), and the site shows it both ways: `<meta name="enamad" content="{code}">` on the home page and an answer at `/{code}.txt`. Both work while the site is still "coming soon". The two ways were read in guides of others ([1](https://woocommerce.ir/enamad/), [2](https://parspack.com/blog/online-business/how-to-get-enamad)), not on the site of e-Namad, and are **to be confirmed with the first application**. The same guides say that the reviewer wants a finished site without sample texts and tries to buy something: a shop in catalogue mode (§3.7) has no cart, so it can be sent back until ordering is on.

## 8. Starter template (`ShopVerticalTemplate : IVerticalTemplate`)

`ShopSettings` in catalogue mode, theme `orak-base`, one shipping method (inactive), and draft pages: about, contact, terms, returns, privacy. What the owner has to write stands in double square brackets, `[[opening hours]]`; a page that still contains `[[`, or has no text, cannot be published. The wording of the legal texts is the tenant's responsibility (Q-08, Q-26).

## 9. Out of scope in this release

Ordering the same again from an old order (F-SHP-21), discounts for one colour, many single-use codes at once, links that apply a code, pictures and questions of buyers in the reviews, search in the long descriptions, search that forgives typing mistakes, suggestions while typing, the number of products beside each filter, price per colour or size, collections, a deposit for anything but sewing to measure, a reminder of the rest that goes by itself, sample orders, shipping price by weight or city, carrier or accounting integrations, marketplaces, instalment payment, refund through the gateway API, receipts with prices, purchase prices and profit, official tax invoices, several gateways per tenant.

## 10. SMS texts (F-SHP-10, F-SHP-19)

Registered as templates in the Kavenegar panel under these names; the text there must be the same as here. `orak-order-new` and `orak-order-rest-paid` go to the owner and hold no buyer data, the others go to the buyer. The last three belong to shops for clothing.

| Template | Sent when | Text |
|---|---|---|
| `orak-order-new` | order `Paid`, to the owner | `سفارش جدید در %token10` ⏎ `کد سفارش: %token` ⏎ `مبلغ: %token2 تومان` |
| `orak-order-paid` | order `Paid`, to the buyer | `%token10` ⏎ `سفارش شما ثبت و پرداخت شد.` ⏎ `کد سفارش: %token` ⏎ `پیگیری: %token2` |
| `orak-order-shipped` | order `Shipped` with a tracking code, or its code corrected with a message, to the buyer | `%token10` ⏎ `سفارش %token ارسال شد.` ⏎ `کد رهگیری: %token2` |
| `orak-login-code` | a buyer signs in | `%token10` ⏎ `کد ورود شما: %token` ⏎ `این کد را به کسی ندهید.` |
| `orak-order-rest` | the staff asks for the rest after a deposit (§12.5), to the buyer | `%token10` ⏎ `باقی‌مانده سفارش %token را اینجا پرداخت کنید:` ⏎ `%token2` |
| `orak-order-rest-paid` | that rest was paid at the gateway, to the owner | `باقی‌مانده یک سفارش در %token10 پرداخت شد.` ⏎ `کد سفارش: %token` ⏎ `مبلغ: %token2 تومان` |
| `orak-size-back` | a size or colour is back (§12.6), to whoever left a number | `%token10 دوباره موجود شد.` ⏎ `%token` |

`%token` is the order code or the code of the sign-in. `%token2` is the amount, the link of the order page or the tracking code, always without spaces. `%token10` is the business name, which may contain spaces; in `orak-size-back` it is the name of the product, and `%token` its address. The rules for tokens and links could not be read from the provider's documentation on 2026-12-22 (not reachable from the build environment): check them when the panel approves the templates.

The code of the sign-in is sent at once by the public app and tried once; a failure is told to the buyer. The other messages go through the outbox: one that fails is tried again for about a day (8 attempts), then it is marked `Failed` and an error is logged. The order does not wait for it. An order that is shipped without a tracking code sends none, because the template needs one. Up to three numbers in the site settings get the message about a new order, each a separate SMS (F-SHP-37); without one the owner gets none. The link needs an active primary domain.

## 11. Reports (F-SHP-29, F-SHP-30)

`/shop/reports`. Sales and payments are for the owner, the stock for all staff without its value. The rules of the numbers are in one place, `SaleEntryReader`, so that two reports never show two numbers for the same thing:

1. **A sale** is an order that was paid, on the day of `PaidAt`, whatever happened to it later. Its amount is that of the goods after all discounts. The shipping is counted apart.
2. **What goes back** is counted on its own day: a return on the day it was written down, a cancelled order on the day it was cancelled, with what earlier returns left of it. So the numbers of a past month never change. Net sales are sales less what went back, and can be negative on a day.
3. Net sales and shipping together are the money that the shop keeps. The other amount of a return (shipping, compensation) counts as returned goods, because nobody says what it was for.
4. A second or late payment that has to go back is no sale. It is in the payments report.
   An order with a deposit is sold in full on the day of the deposit. What the shop keeps of a cancelled order (§12.5) does not go back, so it stays a sale.
5. Days are those of Tehran, months those of the Jalali calendar. A report covers 366 days at most, and one of more than 62 days has a column for each month.
6. "This month" is compared with the same days of the month before, everything else with as many days before it.
7. Metres and pieces are never added up. Amounts are Toman, without tax (Q-25).

The payments report has the money by the day it arrived or by the day the owner noted that it went back, and all that is owed now, by the shop and by buyers after a deposit. It does not know the fee of the gateway or the day it pays out. The stock report has published products and active colours only, the least first; its value is at the price of today.

More reports (F-SHP-30):

| Report | Counts | For |
|---|---|---|
| Best sellers | Net sales by product, colour or category, by amount or quantity. The category is the one of today | owner |
| How long it lasts | Net sales of 30, 60 or 90 days divided by the days on sale (at least 7). Colours that sold nothing are named only when they are older than the period | staff, value for the owner |
| Unfinished orders | Orders by the day they were **placed**, and what became of them until now, with the reason of a cancellation. A cart without an order is not known | owner |
| Places | Orders, net goods and net shipping by province, city and shipping method. Orders in the shop have no place | owner |
| Speed | Orders shipped in the period, from payment to shipping; and all that wait for more than 2 days now | staff |
| Discounts (F-SHP-49) | For each discount the paid orders of the period that had it, their goods after the discount, and what was given. An order with two of them stands in both rows and once in the total | owner |
| Buyers | People who bought in the period: new, or with a purchase before it. Sales in the shop without a number are only counted | owner |

## 12. Shop for clothing (F-PLT-17, F-SHP-50 to F-SHP-55, F-SHP-60 to F-SHP-62)

`Vertical.ClothingShop`, `VerticalModule.Clothing` ([ADR-0025](../02-architecture/adr/ADR-0025-clothing-shop.md)). What is here was found by looking at what shops for clothes do and why clothes come back, not asked for one by one by the product owner: the assumptions are A-26 and A-27 in [PRODUCT.md](../01-product/PRODUCT.md).

### 12.1 Colours in sizes

- A variant is a colour in a size: `ColorName` and `SizeName`, each pair once. What has no size (a scarf) is as in a general shop. At most 200 variants for a product.
- **In the panel** the form has a table, a row for each colour and a column for each size, with the stock in the cells (`GarmentStock`). An empty cell means that this is not offered, 0 that it is sold out. Sizes are typed several at once, taken from a usual series or from the size chart of the product, and sort themselves (`SizeNames.Sort`): numbers, then S to XL, then words.
- **A size that has orders** cannot be deleted. Taken away in the form, it becomes inactive with no stock; when it is added again, it is the same variant, so the reports go on.
- Sold by the piece only. The minimum and the step are not asked; they are 1. Prices stand without "a piece".
- Fit, stretch and sheerness are chosen from short lists; the height of the model and the size worn are optional. All of them stand among the facts of the product.
- **On the page of a product** the sizes of the chosen colour are buttons. None is chosen unless there is only one: a size that nobody looked at comes back. Sold-out sizes are shown, crossed out. A chosen size goes along to another colour.

### 12.2 Size charts and "which size do I need?"

- `/shop/size-charts`, owner and editor (delete: owner). A chart has a name, up to 20 sizes, a note and any of eight measures (`BodyMeasure`) in centimetres, 10 to 250 with one decimal. Two people cannot save over each other. One that is on a product cannot be deleted.
- A chart is of the **body** or of the **garment** laid flat (`SizeChartKind`). Only with a chart of the body does the site answer "which size?".
- The answer (`js/sizes.js`) is the smallest size of the chart whose every measure is at least that of the buyer, of at most three asked measures; one is enough. Between two sizes it says so and takes the larger. A size that is sold out in this colour or that the product does not have is named as such, with sewing to measure as the way out where it is offered. Nothing is asked when the chart calls the sizes something else than the product does (38 against M); the form of the product warns of that. What is typed stays in the browser.
- "How do I measure?" is drawn by us and explained for the measures of the chart only.
- The numbers of "fill in an example" are close to European patterns and not those of the shop; the panel says so.

### 12.3 Sewn to the measures of the buyer

- A switch on the product. It is one more size, stored as `*` (`SizeNames.MadeToMeasure`), which nobody can type as a name; its stock is **how many more orders the shop takes**. An order takes one, a cancelled order gives it back, a return never does. It is not counted as goods in the value of the stock.
- The shop chooses which measures are asked and how many working days it takes; both are needed. The buyer reads the days before buying and in the cart, and gives the measures at the checkout, one set for each such line. The server asks for exactly those; more that is sent is dropped.
- The measures are kept with the line of the order, as the snapshot of it, and are shown to the staff, on the packing slip, in Excel and on the page of the order. They are personal data: they are not in the log or the audit log.
- An order written down by the staff asks for them too.
- The price is that of the product, with the surcharge of §12.5. Something else for a large size is a product of its own.

### 12.4 Finding and buying

- `?size=` in the lists (each may be repeated). It finds only what can be bought in that size, with a colour in that colour. The home page has "shop by size". Sewing to measure is no size to look for.
- "Wear it with": up to four products, chosen by the shop, below the product, as long as they are published.
- The wrong size is a reason of its own for a return (`WrongSize`), in place of the cut that is too short. An exchange is a return without money and a new order of the staff; the help topic `change-size` explains it.
- The report of the best sellers can be grouped by size.

### 12.5 Surcharge and deposit for sewing (F-SHP-54)

[ADR-0026](../02-architecture/adr/ADR-0026-deposit-for-sewing.md). Both are off until the shop fills them in, and both count only for what is sewn to measure (A-27).

- **Surcharge:** an amount on the product, added to its price for sewing before discounts. The page shows the price of sewing beside the choice, and the total follows the chosen size. A product that is only sewn has its price as the price, and no surcharge.
- **Deposit:** a percentage of the shop, 10 to 90, of the sewn lines after all discounts. The rest is rounded down to whole Toman. Ready clothes and the shipping are paid in full at once, and so is everything when the rest would be below 10,000 Toman. The page of the product, the cart and the checkout say what is paid now and what later; a checkout that was opened before the percentage changed asks again.
- **The rest** can be paid on the page of the order from the moment the deposit is there. The staff sends the link by SMS when the dress is ready (at most once an hour), or notes that the money came by card, terminal or cash, for an order of the site too. The owner gets an SMS when the gateway brought it.
- A payment of the rest counts only when it is exactly what is owed then, and once. One that comes after a cancellation, a return that changed the amount, or another payment waits as "refund due".
- **Shipping:** an order that owes something is not in the list for tracking codes and cannot be marked as shipped, unless the staff ticks that it leaves all the same (paid at the door).
- **Cancelling** by the owner: how much goes back is asked when something sewn is in the order, filled in with everything. What is kept is shown to the buyer.
- **Returns** make the rest smaller before money goes back; the form says how much really has to be paid.
- **Orders of the staff** on the phone can take the deposit or everything; over the counter everything is paid.
- The orders have a tab "rest due" with its count, the dashboard a tile, and the report of the payments a list with the total.

### 12.6 "Tell me when it is back" (F-SHP-55)

- On by default, one switch in the shop settings. Below the sizes of a product with something sold out stands a link to `/shop/p/{slug}/alert`, a page of its own that works without JavaScript: which colour and size, and a mobile number (filled in for a buyer who is signed in). Sewing to measure is not offered there.
- **When the stock reaches the smallest quantity again**, for whatever reason, everybody who waits for it gets one SMS, all at once and between 9:00 and 22:00 in Tehran, and is forgotten. Nothing is reserved, and the page says so. A product that is not published, a size that is inactive or a site that is not active tells nobody; the number goes on waiting.
- A number is kept until its message, at most 90 days. It is used for nothing else, stands in no list of buyers and is never shown to the staff: the report of the stock says only how many wait for what.
- Limits, because anybody can type any number: 10 open requests for a number, 30 a day for an address, the general limit of forms per shop and hour, signed form token, a trap for programs. The page does not tell whether a number was there already.
- `StockAlertWorker` (CMS app, every minute) sends at most 200 for a shop in one run. The message holds the address `/shop/v/{variant id}`, because the one of the product has the name in Persian and is too long for the provider; it leads to the product with that size chosen.

### 12.7 Following the sewing

Design and the reasons behind it: [SEWING-PROGRESS-PLAN.md](../07-project-management/SEWING-PROGRESS-PLAN.md).

- A garment that is sewn to measure goes through `SewingStage`: cutting, sewing, fitting, ready. Each stage that was reached is a `SewingStep` of its order line, with an optional note (500 characters) and up to 6 photos for the buyer. The stage of a garment is its highest step and is stored nowhere else.
- **It moves forward only**; a stage may be left out. The latest step can be taken back, and with it its note and photos. Note and photos can be changed at any time, also after the delivery, because a buyer may ask for a photo to go.
- **It never changes the status of the order**, except that the first step of a paid order begins its preparation. While the order is `Paid` or `Preparing` stages can be recorded and taken back. A garment that came back whole is out of it. Recording, shipping and cancelling take the same lock on the order; two people at once: the second is told that somebody was quicker.
- **In the panel**: `/shop/sewing` ("sewing jobs", `HandleOrders`, only in a `ClothingShop`) lists the garments that are with the shop, the longest paid first, with a tab for each stage and one for those that wait. The page of the order has the same with all steps. Sending off an order whose garment has steps but is not ready gives a warning, not a refusal; a shop that does not record stages sees none.
- **On the page of the order** the buyer sees the way of each garment that has a step, its dates, notes and photos, and the state sentence of the page says the same; so does "my orders". Before the first step nothing is shown: an empty table would say "they have not come to me". A stage that was left out is not shown.
- **Photos are private** ([ADR-0027](../02-architecture/adr/ADR-0027-private-images.md)): not in the library, not under `/media`, opened only with the link of the order they belong to, and no cache of others keeps them. In the panel they need the sign-in and `HandleOrders`.
- **No SMS is sent for a stage.** When a garment becomes ready and something is still owed after a deposit (§12.5), the staff can tick that the buyer gets the SMS with the link to pay the rest; it is not ticked by itself, because other garments of the order may not be ready. The page of the order offers a ready message to copy for the messenger the shop writes with. A promised date is not asked for; the shop can write one into the note.

## 13. Reviews of buyers (F-SHP-67 to F-SHP-69)

[ADR-0029](../02-architecture/adr/ADR-0029-reviews-only-from-buyers.md). Why it is so, and what was left out: [PRODUCT-REVIEWS-PLAN.md](../07-project-management/PRODUCT-REVIEWS-PLAN.md). Look and texts: [REVIEWS.md](../03-design/REVIEWS.md). In all three kinds of shop; one switch in the shop settings (`OffersReviews`, on by default) takes everything off the site without deleting anything.

**Who writes** (`ReviewRules.Arrived`): whoever holds the link of an order that is `Delivered`, or that was shipped 7 days ago, because not every shop notes a delivery. An order without a mobile number (over the counter) has no review.

- One `ProductReview` for a product and a mobile number, also when two forms arrive at once (unique index). It belongs to the line of the order it was written with. **Only the link of that very order shows, changes or deletes it**: the number of an order is not verified, so anybody can order for the number of somebody else.
- Stars are required; the text (1000 characters) and the name that is shown (40, the first name of the recipient is filled in) are not. The number, the address and the full name of the order are never shown.
- "How did the size fit?" is asked for clothes with a size, not for what is sewn to measure: that says nothing to others.
- `/shop/p/{slug}/review` finds the order of a buyer who is signed in, by the account or by the number; the link stands on the product only where buyers can sign in. The page of an order and "my orders" ask for a review of what arrived.
- Characters that turn the text around them are taken out, and more than one empty line in a row.

**Who decides**: the staff (`ModerateReviews`, owner and editor), on `/shop/reviews`. A new review waits, and so does one that its buyer changed; one that was sent unchanged stays as it is. A decision names the version that was read (`RowVersion`): a text that changed meanwhile is not published. Refusing needs one of four reasons (`ReviewRejectReason`), which the buyer reads; that a review is negative is none of them. The answer of the shop stands below the review and publishes nothing by itself. The text of a buyer cannot be edited. Decisions are audited without the text.

**What visitors see**: only `Approved` ones. The average is counted from them and stored nowhere. The product shows it below its name, the four newest reviews, and from 6 reviews on how the stars are spread, from 3 answers on how the size fits. A card has the average with its count. Without a review there is no empty star, only a quiet line. The cards need one query for the whole shop, whose answer is kept with the other data of the catalogue (F-PUB-07); a decision, a change or a deletion empties it and the page cache like any change of the catalogue.

Everything works without JavaScript.
