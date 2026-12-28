# Roadmap

> References feature IDs from [FEATURES.md](FEATURES.md) (single owner of scope and acceptance criteria — **not repeated here**). Each phase ends with a **demoable, tested increment** and exit gate. Within a phase, features are ordered so each is independently testable. No dates are given: the team size and velocity are unknown; estimate after Phase 0.
>
> The product owner asked for implementation to start on 2026-12-12.

## Shop pilot: one-month plan

Decided by the product owner on 2026-12-22: a fabric shop with online payment goes live **first**, by **2027-01-21** (1 Bahman 1405). Until the pilot is live, **"the next feature" is the first unfinished row below**, not the next phase; the phases then continue with what is left. Scope: [SHOP.md](../04-modules/SHOP.md).

### Is a month enough?

On 2026-12-22 the code for all items of the list is written; the adapter for Zarinpal has not talked to Zarinpal yet. What decides the date now is outside the code: e-Namad and the gateway contract, the domain, the content of the shop, and the setup of the Windows host. They run on other people's schedules, so the checkpoints below stay in force.

### Order of work

| Step | Target | Features (in order) | Result |
|---|---|---|---|
| **S1** Site skeleton | 28 Dec (7 Dey) | F-IDN-06 · F-PLT-08 · F-DOM-01ˢ · F-PUB-01ˢ · F-DOM-02 · F-CNT-01ˢ · F-PLT-03ˢ · F-PLT-09 | A Shop tenant is created from the command line, its owner signs in, its empty site answers on its address |
| **S2** Catalogue | 3 Jan (13 Dey) | F-MED-01 · F-MED-02 · F-MED-05 · F-CNT-06 · F-SHP-01 · F-SHP-02 · F-PUB-03 · F-SHP-03 | The customer enters fabrics with photos and sees them on the site |
| **S3** Live as a catalogue | 7 Jan (17 Dey) | F-SHP-12 · F-PUB-05 · F-SEO-01ˢ · F-SEO-05ˢ · F-DOM-04ˢ · F-OPS-01ˢ · F-OPS-02 | The shop is on its own domain without online payment, which is what e-Namad and the gateway can review |
| **S4** Orders and payment | 14 Jan (24 Dey) | F-SHP-04 · F-SHP-05 · F-PUB-06 · F-SHP-06 · F-SHP-07 · F-SHP-08 · F-SHP-11 · F-SHP-09 | A test order is paid in the gateway sandbox and handled in the CMS |
| **S5** Finish and launch | 21 Jan (1 Bahman) | F-FRM-06ˢ · F-FND-10 · F-SHP-10 · F-SEO-03 · F-SEO-04 · F-SHP-13 · F-SHP-14 · F-OPS-03ˢ · F-OPS-05ˢ | Rows marked "Before sales" in the [review queue](REVIEW-QUEUE.md) reviewed; one real payment made and refunded, then online ordering switched on |

ˢ = a smaller first slice for the pilot; the rest of the feature stays in its phase. Where a `Dep` in FEATURES.md names a deferred feature, this table wins:
- F-PUB-01, F-CNT-01, F-PLT-03: `orak-base` theme with logo and colours only; settings without the media library (the logo upload is added with F-MED-05); no menus or block pages in provisioning; the `Trial` plan row is seeded, limits are not enforced.
- F-SEO-01, F-SEO-05, F-DOM-04: for the shop's own pages and the domain set by the CLI, without F-PUB-02 and F-DOM-03.
- F-FRM-06: the `OutboxMessage` table and its worker, for SMS; no form submissions. The signed form token of F-FRM-02 is built with F-SHP-06.
- F-OPS-01: build artifact, migration bundle and a documented manual deployment. F-OPS-03: uptime probe, error and backup alerts. F-OPS-05: the SECURITY §11 items that apply to the pilot.

**Deferred until after the pilot:** the block editor and pages (F-CNT-02 to 05, 07 to 12), rendering of block pages (F-PUB-02), storage quota (F-MED-07), forms and inbox, subscriptions, self-service domains, the offline part of the PWA (F-PWA-03, 04), and the whole Bakery vertical.

### Checkpoints

| Date | Must be true | If not |
|---|---|---|
| **27 Dec** (6 Dey) | Hosting (chosen: the owner's Windows server) and the shop's domain (Q-27) are settled; the customer has started e-Namad and the gateway (Zarinpal, Q-23); the CMS was tried from an Iranian network (F-FND-06) | Each lost day moves the launch by a day |
| **3 Jan** (13 Dey) | S2 is done: real fabrics are visible on a public address | **Switch this customer to a ready-made shop** (WooCommerce on an Iranian host). 18 days are enough for that; later they may not be. ORAK continues without the deadline |
| **14 Jan** (24 Dey) | A sandbox payment runs end to end with the F-SHP-08 failure tests green | Launch on 21 Jan as a catalogue with orders by phone, and switch payment on later. Do not launch payment with failing tests |
| **18 Jan** (28 Dey) | e-Namad and gateway are active, products and legal pages are entered by the customer | Same: catalogue launch, payment when they arrive |

### What only the customer or the product owner can do

Domain · e-Namad · gateway contract · Kavenegar account and message templates ([SHOP.md](../04-modules/SHOP.md) §10) · shipping methods and prices (Q-24) · returns policy for cut fabric (Q-26) · photos, prices, colours and stock of the products · one test payment with a real card.

## Phase overview

| Phase | Theme | Features | Exit gate (demo + tests) |
|---|---|---|---|
| **0** | Foundation | F-FND-01 → 10 (F-FND-10 real adapter: Kavenegar) | Two apps boot; DB + tenancy infra; isolation & architecture suites green in CI; Blazor circuit spike decision recorded |
| **1** | Identity & Platform core | F-IDN-01 → 09, F-PLT-01, 03, 07, 08, F-SUB-01 | SuperAdmin logs in, provisions a tenant (service-level), owner logs in to an empty CMS; matrix tests green |
| **2** | Super Admin UI & tenant lifecycle | F-PLT-02, 04, 05, F-SUB-02, 03, 05, F-DOM-01, 02 | Super Admin manages tenants end-to-end on `*.orak.localhost`; suspend/archive proven |
| **3** | Media | F-MED-01 → 04, 06 | Owner uploads/organizes images; variants generated; usage tracking; hostile-upload fixtures rejected |
| **4** | Content engine & public rendering | F-CNT-01, 02, 03, 04, 12 · F-PUB-01, 02, 04, 05, 06 · F-MED-05 · F-SEO-01, 05 | Pages and core-A blocks can be stored; the public renderer serves a published version (seeded by test fixtures/dev seeder), themed, cached and invalidated; editor UI and the publish workflow follow in Phase 5 |
| **5** | Editor & publishing | F-CNT-05, 06, 07, 08, 09, 10, 11, 14, 15 · F-SEO-02 | Full page lifecycle (edit → preview → publish → rollback) with cache invalidation; public site live per tenant |
| **6** | Forms & inbox | F-FRM-01 → 09 | Contact form → inbox → status → SMS + email (fake senders), anti-spam paths tested |
| **7** | Bakery vertical | F-BAK-01 → 11 · F-PUB-03 · F-SEO-03, 04 | Bakery pilot site complete on staging: catalog, branches, cake/order requests, SEO |
| **8** | *(intentionally empty: Cooking Teacher moved to Phase 13, R1.1; numbers kept stable for cross-references)* | – | – |
| **9** | Domains | F-DOM-03, 04, 06 (F-DOM-05 when unblocked) | Custom domain verified, primary redirect, takeover tests green; TLS automated or manual runbook proven |
| **10** | PWA | F-PWA-01, 02, 05 | Valid manifest, icons and install hint on pilot tenants (service worker and offline page are post-MVP) |
| **11** | Subscription enforcement & hardening | F-SUB-04, F-MED-07, F-OPS-01, 02, 03, 05 | Limits enforced, backups/monitoring live, security checklist done (load tests F-OPS-04 post-MVP) |
| **12** | Bakery pilot & launch | F-OPS-06 | MVP exit criteria in MVP-SCOPE §5 met |
| **13** | Cooking Teacher vertical (R1.1) | F-CKT-01 → 10 | Cooking pilot tenant live on production for 2 weeks; follows [ADDING-A-VERTICAL.md](../04-modules/ADDING-A-VERTICAL.md) as its first real test |
| **Post-MVP** | — | F-PLT-06, F-CNT-13, F-CNT-16, F-PWA-03, 04, F-OPS-04, F-DOM-07, F-DOM-08, F-PWA-06, F-SUB-06, F-OPS-07, items in MVP-SCOPE §3–4 | Re-plan after pilot |

> F-OPS-01 (CI/CD) should be started with Phase 0 for PR gates and completed (deploy stages) in Phase 11; F-OPS-02/03 may begin as soon as a staging environment exists (earliest after Phase 2). Practical rule: **set up staging by the end of Phase 2.**

## Progress

Phase 0, as of 2026-12-12:

| Feature | State | Remaining |
|---|---|---|
| F-FND-01 Solution skeleton & CI | Implemented | – (CI green on `main` since f20d32b) |
| F-FND-02 SharedKernel | Implemented | – |
| F-FND-03 DbContext & first migration | Implemented | Re-verify collation support on the real host (Q-05) |
| F-FND-04 Tenancy infrastructure | Implemented | – (`ITenantCache` came with F-PUB-07) |
| F-FND-05 Isolation & architecture tests | Implemented | Real tenant-owned entities and HTTP-level IDOR tests arrive with features |
| F-FND-06 Blazor circuit spike | **Not done** | Needs a manual test from Iranian networks; required before editor UI (Phase 5) |
| F-FND-07 Localization, RTL, Jalali | Implemented | RTL screenshot checks come with E2E |
| F-FND-08 Logging, health, error pages | Implemented | CMS request logs carry `TenantId` (tested with F-IDN-05); the public app's carry it since F-DOM-01 (not tested separately) |
| F-FND-09 Options validation | Implemented | – |
| F-FND-10 SMS abstraction | Implemented | The Kavenegar adapter was tested against a stub only: the real service needs an API key and registered templates, and was not reachable from the build environment. Send one real message from the host before launch |

Phase 1, as of 2026-12-14:

| Feature | State | Remaining |
|---|---|---|
| F-IDN-01 Identity setup, roles, seeding CLI | Implemented | SuperAdmin creation is audited; other user and role changes are audited by their own features |
| F-PLT-01 Tenant, Plan, Subscription entities & `AuditLog` | Implemented | Deny UPDATE/DELETE on `AuditLogs` to the app login through a database role at deployment |
| F-PLT-08 Vertical catalogue & template contract | Implemented | Blocks do not ask the catalogue yet: they do with F-CNT-02. `orak-chef` is added with F-CKT-09, `Shop` came with F-PLT-03 |
| F-IDN-02 Login/logout (CMS) | Implemented | `__Host-` cookie over `http://localhost` checked in headless Edge only |
| F-IDN-03 Lockout & login rate limit | Implemented | No unlock tool; a lock does not end open sessions. Set `TrustedProxies` at deployment (DEPLOYMENT §3). `ForwardedHeaders`, done here for both apps, covers that part of F-PUB-06 |
| F-IDN-04 Forced password change | Implemented | – |
| F-IDN-05 Tenant context from claims & session checks | Implemented | The circuit handler is tested by calling it directly with a recording `NavigationManager`, not over a real SignalR connection; the redirect in a browser was checked by hand in headless Edge (as the circuit opens, on a new connection, and on activity after 5 minutes). Circuit limits: SECURITY §2 |
| F-IDN-06 Authorization policies & matrix tests | Implemented | The reload link of the reconnect dialog and the in-circuit access-denied message have not been checked in a real browser |
| F-DOM-01 `TenantDomain`, resolver & cache | Implemented | – |
| F-PUB-01 Public app shell & theme layout | Implemented (Shop pilot slice) | `orak-base` only. No menus. The CMS security headers are not built |
| F-DOM-02 Platform subdomain handling | Implemented | — |
| F-MED-01 `IFileStorage` & local disk | Implemented | Checked on Linux only |
| F-MED-02 Upload pipeline & variants | Implemented | Variants are made during the upload, not by a worker (ADR-0016). The `og` variant comes with F-SEO-01; the icons of F-PWA-02 are drawn on demand. Checked on Linux only |
| F-MED-03 Media library UI | Implemented | No sorting and no selection of several images to delete. Checked in headless Chromium only |
| F-MED-04 Media picker component | Implemented | Used by the logo, the hero, categories, colours, product images and the rich text editor |
| F-MED-06 Usage tracking & delete rules | Implemented | For what exists so far: settings, shop settings, categories, products and store pages. A deleted image cannot be restored in the CMS, although its files stay for 30 days |
| F-MED-07 Storage quota | Not started, except for the space in use | The library shows how much space the images take. The limit waits for F-SUB-01 and Q-01 |
| F-MED-05 Public media endpoint | Implemented | Also in the CMS, for signed-in staff. |
| F-CNT-06 Rich text editor & sanitizer | Implemented | Used by the category, product and page forms. The editor was checked in headless Chromium only, not on a real phone keyboard |
| F-SHP-01 Shop module & categories | Implemented | `ShopSettings` has the hero fields and the ordering switch only; its form and the other fields come with their features. CMS pages of another vertical answer 404; the public routes follow with F-PUB-03 |
| F-SHP-02 Products, colours, stock and images | Implemented | No bulk archive and no warning about unsaved changes. Checked in headless Chromium only |
| F-PUB-03 Module route plumbing | Implemented (Shop pilot slice) | A route of another vertical gets the same 404 as an unknown path. – |
| F-SHP-03 Public catalogue | Implemented | Checked in headless Chromium only, with JavaScript off |
| F-SHP-15 Product search and filters | Implemented | No number of products beside each choice. Checked in headless Chromium only |
| F-SHP-16 Buying without mistakes | Implemented | What needs JavaScript (− and +, the bar on a phone, the live total, copying) has no automated test, because there are no browser tests yet: checked by script in headless Chromium at 360, 820 and 1366 px, and the whole way without JavaScript at 360 px. Not tried on a real phone |
| F-SHP-17 Look of the shop | Implemented | The gallery script has no automated test: checked in headless Chromium at 360, 390, 820 and 1366 px, with a throttled network too. Not tried on a real phone. The rich text editor has no tables, so a table pasted into a guide loses its columns |
| F-SHP-18 Finding a fabric | Implemented | The families of colours were tried with the 32 colours of the demo shop and some more. No tolerance for typing mistakes |
| F-SHP-19, F-SHP-20 Buyer sign-in, own orders, saved addresses | Implemented | Migration `BuyerAccounts`. No real SMS was sent yet: the template `orak-login-code` has to be registered at Kavenegar, and the public app needs the SMS settings (SHOP §10, DEPLOYMENT §3). The script of the code page was checked in headless Chromium at 360 and 1280 px, not on a real phone, neither was the filling in of the code from the SMS |
| F-PWA-01, 02, 05 Installing the site on a phone | Implemented | The bar and the condition of the browser were tried in Chromium 159 at the size of phones, not on a real phone; neither was a payment inside the installed site (RQ-32). No service worker, so without a connection the browser shows its own error |
| F-PUB-04 Output caching & invalidation | Implemented (for the pages that exist) | Built before F-PUB-02, on which it depends in FEATURES.md: block pages, preview and themes join with their features. In the memory of one public process. Searches are not kept. Not measured under load (F-OPS-04) |
| F-SHP-12 Store pages and starter template | Implemented | The starter pages are given to new tenants only. The legal texts are the owner's to write (Q-08, Q-26) |
| F-SHP-04 Cart | Implemented | — |
| F-SHP-05 Shop settings and shipping methods | Implemented | One merchant code; a gateway that needs more fields (Q-23) changes the form with F-SHP-07. Online ordering can be switched on only where a gateway is configured |
| F-SHP-06 Checkout and order creation | Implemented | Checked in headless Chromium only |
| F-SHP-07 Payment gateway contract and adapter | Implemented | Zarinpal, compared with their manual but tested against made-up answers only: try it in their sandbox before launch ([SHOP.md](../04-modules/SHOP.md) §4). To try payments on the test host: `Payments:Provider = Fake`, with `ASPNETCORE_ENVIRONMENT` other than Production |
| F-SHP-08 Payment return, verification and reconciliation | Implemented | The worker runs in the CMS app, so that app has to be running all the time (IIS: `AlwaysRunning`, no idle time-out). An order whose payment stays unclear keeps its stock until the gateway answers or the owner cancels it. |
| F-SHP-11 Buyer order page | Implemented | The page of an order never expires (retention: Q-15) |
| F-CNT-14 Contact button | Implemented | No migration, no setting: it follows the contact details of the site. The logo of Rubika is drawn by hand and has to be compared with the official file. Checked in headless Chromium only, no real phone or Safari |
| F-CNT-18 Icons of the social networks | Implemented | No migration: the ids of own icons lie in `SocialLinksJson`. Only JPEG, PNG and WebP, no SVG. The logo of Rubika is drawn by hand (F-CNT-14). Checked in headless Chromium only |
| F-CNT-19 Signs of waiting in the CMS and on the site | Implemented | No migration, no setting. Rules: [DESIGN-SYSTEM.md §7.1](../03-design/DESIGN-SYSTEM.md#71-waiting-in-the-cms-and-on-the-public-sites-f-cnt-19). Tried in Chromium with a slowed server and database, not on an iPhone. |
| F-CNT-20, F-CNT-21, F-CNT-22 Help in the panel, setup step by step, 20 topics | Implemented | No migration, no setting. The texts are files in `src/Orak.Web.Cms/Help/`, the pictures are taken again with [tools/panel-help](../../tools/panel-help/README.md) when a screen changes. Tried in Chromium at 360 px, not on a real phone and not yet by a customer (PANEL-HELP-PLAN §8). |
| F-CNT-23 Asking for support | Implemented | Migration `SupportContact` (two columns). Until it has run, the help has no support button and only the page `/platform/settings` fails. Nothing is shown until the Super Admin enters a number or a link there. |
| F-CNT-24 Light and dark | Implemented | Public sites only. Checked in headless Chromium at 320, 360 and 1280 px, all pages of a purchase in both, contrast with axe; not on a real iPhone. The owner cannot turn it off or choose the first look: nobody asked for it yet |
| F-CNT-17 CMS usability | Implemented | Left: the times of the steps of an order need columns (CF-01 of [CMS-PRODUCT-REVIEW](CMS-PRODUCT-REVIEW.md)); the forms for a new user and a new site report the errors of the server one at a time. Checked in headless Chromium only, no real phone |
| F-SHP-09 Order management (CMS) | Implemented | No editing of an order and no partial refunds. The date filter has fixed periods, no date picker. Checked in headless Chromium only; the slip was not printed on paper |
| F-FRM-06 Outbox | Implemented (Shop pilot slice) | SMS only, no email. Failed messages are in the log and the table, not yet visible in the CMS. SMS are not counted per month (`maxSmsPerMonth`) |
| F-SHP-10 Order SMS | Implemented | Needs the templates in the Kavenegar panel (SHOP.md §10) |
| F-SHP-22 to F-SHP-28 Order file, orders of the staff, returns, quick change | Implemented | Migration `OrderHistoryAndReturns`, which also fills the history of older orders from the audit log. The names in the history are those of today. Asking the gateway again about a payment was tried with the fake gateway only. Checked in headless Chromium only |
| F-SHP-29 Reports: sales, payments, stock | Implemented | Each report reads the orders of its days into memory, which is fine for some ten thousand a year. |
| F-SHP-30 to F-SHP-37, F-CNT-15 More reports, Excel, many orders at once, prices, low stock, buyers, free shipping, announcement | Implemented | Migration `LowStockFreeShippingAndAnnouncement` (columns only). The Excel files were opened with a library, not with Excel itself. Not built: everything with P3 in [CMS-PRODUCT-REVIEW](CMS-PRODUCT-REVIEW.md) |
| F-SHP-38 to F-SHP-40 Account of the buyer: orders, page of an order, addresses | Implemented | No migration, no setting. Not built: P3 of [ACCOUNT-PRODUCT-REVIEW](ACCOUNT-PRODUCT-REVIEW.md) and buying again (F-SHP-21). The tracking page of the Post could not be opened from here. Checked in headless Chromium only, no real phone or Safari |
| F-PLT-10 to F-PLT-13 Activity log, password of an owner, primary domain, health of the shops | Implemented | DNS, IIS and the certificate of a domain stay work on the server. The health page knows the last run of the background jobs only since the CMS started. Sign-ins are only in the log of the platform |
| F-SHP-41, F-PLT-14 Footer, last line of every site | Implemented | Migration `PlatformSettings` (one new table). Until it has run, the sites show the default line and only the page `/platform/settings` fails. One line for all sites: hiding it for one site stays with `removeBranding` (Q-01). Not tried on a real phone |
| F-SHP-42 to F-SHP-44 Tape measure, "how much do I need?", its numbers in the panel | Implemented | Migration `LengthGuides` (one new table). Until it has run, the shop uses the first numbers and only the page `/shop/length-guide` fails. The numbers are estimates (Q-28). The scripts are checked in headless Chromium only, by hand and not by tests; no real phone or Safari |
| F-SHP-45 to F-SHP-49 Discounts: sale, by length, of the purchase, code; panel, orders, report | Implemented | Migration `Discounts` (three new tables, new columns in `Orders` and `OrderLines`): **until it has run, orders cannot be placed or read.** What the scripts do is checked in headless Chromium only, by hand and not by tests; no real phone or Safari. Choices the product owner has not confirmed: [DISCOUNT-PRODUCT-PLAN](DISCOUNT-PRODUCT-PLAN.md) §9 |
| F-STU-01 to F-STU-05 Studio: content, public site, films, requests, private links | Implemented | Migration `Studio` (new schema; the CHECK of `Tenants.Vertical` gets one more value). Tried in Chromium, not on a real iPhone. A film is not converted: only MP4 with H.264. New SMS templates (STUDIO §8) have to be registered |
| F-STU-06 Hand-over to the automation system | Implemented, our side | Tested against a stub. The endpoint has to be built in the automation system of the customer |
| F-STU-08 Button to the booking site | Implemented | Migration `StudioBooking` (two new columns in `StudioSettings`): **until it has run, every page of a studio site and its settings page fail.** Needs the release of NextManageStudio with `Tenant.BookingUrl` and a key of the studio; until then the address typed by hand counts |
| F-STU-07 Player of a video service | Implemented, **not tested with Negavid** | How the player gets the number of the viewer, a second mark from the service, and upload from our panel are open: the documentation could not be read completely |
| F-PLT-15 Kind of a new site: shop or not, fabric or not | Implemented | Migration `GeneralShop` (only the CHECK of `Tenants.Vertical`). Until it has run, a new shop without fabric cannot be made; everything else works. 113 pages of a fabric shop, panel and site, were compared with the version before: no difference. The kind cannot be changed later. Sizes, weight and other properties of goods are not built |
| F-PLT-16 Correct the address and the owner's mobile of a site | Implemented | No migration and no setting. The address stays fixed once a site has been activated. Only the owner's number can be freed; the numbers of the editors of an archived site stay taken. Whether DNS and the certificate of an address are ready is not checked, only said |
| F-PLT-17, F-SHP-50 to F-SHP-53 Shop for clothing: sizes, size charts, sewing to measure, shop by size | Implemented | Migration `ClothingShop` (new columns in `ShopProducts`, `ShopProductVariants` and `OrderLines`, two new tables): **until it has run, no shop can show a product or take an order.** The scripts are checked in headless Chromium only, no real phone or Safari. The example numbers of a size chart are to be checked by a boutique (A-26). Reviews that say how it fits: F-SHP-67 |
| F-SHP-54, F-SHP-55 Surcharge and deposit for sewing, SMS when a size is back | Implemented | Migration `DepositAndStockAlerts` (new columns in `Orders`, `OrderPayments`, `OrderReturns`, `ShopProducts` and `ShopSettings`, one new table): **until it has run, no shop can show a product or take an order.** Three more templates have to be registered at Kavenegar ([SHOP §10](../04-modules/SHOP.md)): until then those messages fail and wait in the file of the order. No deposit was paid at the real gateway yet |
| F-SHP-60 to F-SHP-62 Stages of the sewing, with private photos | Implemented | Migration `SewingProgress` (a column in `MediaAssets`, one index made again, two new tables): **until it has run, no site can show or upload a picture.** Tried in headless Chromium only, no real phone or Safari. Not built: an SMS for a stage, a promised date, stages of the shop's own |
| F-SHP-63 Proof of the domain for e-Namad | Implemented | Migration `ShopDomainProof` (one new column of `ShopSettings`): until it has run, the home page of a shop and its settings fail. Not tried with e-Namad itself |
| F-SHP-64 to F-SHP-66 SnappPay and Digipay beside the card | Implemented | Migration `InstallmentPayments` (new columns in `OrderPayments` and `ShopSettings`): **until it has run, no shop can show a page.** Written without an account and without the official manuals: try both with the accounts of the shop before switching them on ([SHOP §4.1](../04-modules/SHOP.md)). Not built: cancelling and refunding by their API, instalment prices on the product page |
| F-SHP-67 to F-SHP-69 Reviews of buyers, on the site and in the panel | Implemented | Migration `ProductReviews` (a column in `ShopSettings`, one new table): **until it has run, no shop can show a page.** On by default, also for the shops there are. Tried in headless Chromium only, no real phone or Safari. Not built: pictures of buyers, an SMS that asks for a review, questions and answers |
| F-SHP-80 to F-SHP-82 Favourites of guests and buyers | Implemented | Migration `BuyerFavorites` (one new table): until it has run, the favourites of buyers who are signed in fail, and the rest of the shop works. Tried in headless Chromium only, no real phone or Safari. No report of the most kept products and no message about a lower price yet ([FAVORITES-PRODUCT-PLAN](FAVORITES-PRODUCT-PLAN.md)) |
| F-PUB-06 Rate limiting & hardening | Implemented | The limits of forms and checkout come with them (F-FRM-02). `ForwardedHeaders` was done in F-IDN-03. Limits are per process |
| F-PUB-07 Kept data of the pages, in memory or Redis | Implemented | Public app only. New settings, all optional: `Cache:Redis`, `Cache:KeyPrefix`, `Features:DataCache`. Tried with a real Redis in the tests, not on the Windows host, where there is none. The page cache, the rate limits and the codes of sign-in stay in the memory of one process |
| F-OPS-08 Queries of a large shop | Implemented | Migration `QueryIndexes` (indexes only). The apps work without it, only slower. Left as they are: a price change of thousands of products at once and the stock of an order, which lock row by row on purpose; the last pages of very long lists. No load test with many visitors at once (F-OPS-04) |
| F-OPS-09 Security review | Implemented | No migration. New settings, all optional: `Security:RequireHttps` (to be turned on on the server), `RateLimits:UnpaidOrdersPerMobile`, `RateLimits:UnpaidOrdersPerIp`. The server itself was not looked at |
| F-PUB-05 Error pages & status pages | Implemented | The 500 page stays the plain one without the layout, because the cause may be in the layout or the database. While a tenant is `PendingSetup` nobody can see the site, its owner included (no preview yet): run `activate-tenant` to look at it. |
| F-SEO-01 Head metadata | Implemented (Shop pilot slice) | Preview images use the `lg` size, no 1200×630 variant. No `CanonicalUrl` or `NoIndex` fields to edit |
| F-SEO-03 Sitemap & robots | Implemented (Shop pilot slice) | Shop only; the pages of other verticals join with their features. Not yet given to Google: the owner adds the domain in Search Console after launch |
| F-SEO-04 JSON-LD builders | Implemented (Shop pilot slice) | `Store`, `Product` with `Offer`, `BreadcrumbList`. Not checked with the test tool of Google, which needs a public address |
| F-SHP-13 Shop SEO | Implemented | Redirects for products, categories and store pages; F-CNT-11 reuses the table and lookup for pages |
| F-SHP-14 Trust badge | Implemented | Address and markup of e-Namad are from general knowledge: compare them with the code the customer receives |
| F-SEO-05 Clean URLs | Implemented (Shop pilot slice) | HTTP to HTTPS is left to the web server; HSTS is sent on HTTPS |
| F-DOM-04 Primary domain & redirects | Implemented (Shop pilot slice) | The primary domain is set with `set-domain`; owners cannot choose it yet |
| F-OPS-01 CI/CD pipeline | Partly (Shop pilot slice) | The test host is deployed from `stage` ([DEPLOYMENT §12](../06-development/DEPLOYMENT.md)), with a migration script instead of a bundle. Production was installed by hand on the same server on 2026-12-27 ([DEPLOYMENT §13](../06-development/DEPLOYMENT.md)); there is no workflow for it |
| F-OPS-02 Backups & restore rehearsal | Partly: runs every night in production since 2026-12-27 | `deploy/windows/backup.ps1` made its first backup on the Windows host on 2026-12-27, on disk C only. To do there: log backups and one restore rehearsal. The product owner downloads the backups every night; a second place on another machine comes later |
| F-OPS-03 Monitoring, alerts, runbooks | Script ready, not running (Shop pilot slice) | `deploy/windows/watch.ps1` was tested with PowerShell on Linux, not on the Windows host. To do there: the scheduled task and a try with Telegram. No probe from another network yet |
| F-OPS-05 Security verification | Partly (Shop pilot slice) | CMS security headers built; no package with a known vulnerability on 2026-12-22. Left of SECURITY §11: scan of the live hosts, limits under load, restore rehearsal, secrets of production, one real payment and refund |
| F-CNT-01 Site settings | Implemented (Shop pilot slice) | No favicon of its own (F-PWA-02 draws the icons from the logo) or share image (F-SEO-01). A tenant without a settings row gets one with the first save. The default SEO texts are stored but not used until F-SEO-01. |
| F-PLT-03 Tenant provisioning service | Implemented (Shop pilot slice) | Always the `Trial` plan with placeholder limits and length (Q-01), which nothing enforces. No starter pages or menus. No authorization in the service: `TenantManagement` adds it for the CMS. Adds `Vertical.Shop` and its catalogue entry, taken out of F-SHP-01, so that a Shop tenant can exist |
| F-PLT-09 Tenant CLI | Implemented | `create-tenant`, `activate-tenant`, `set-domain`, `reset-owner-password`, `reset-superadmin-password` |
| F-PLT-02 Super Admin shell | Implemented | The menu has no entries for features that do not exist yet. Checked in headless Chromium only |
| F-PLT-04 Tenant management UI | Implemented | No plan field and no plan filter until there is more than one plan (F-SUB-01, Q-01). A new password for an owner and a custom domain are still set from the command line |
| F-PLT-05 Suspend / reactivate / archive tenant | Implemented | The hostname of an archived tenant is not freed. Archiving can be undone |
| F-PLT-07 Audit log viewers | Implemented | Fixed periods, no date picker. Logins belong to no tenant, so they are found by user, not by tenant. No index for the unfiltered list: add one when the table grows |
| F-IDN-07 Tenant user management | Implemented | Editors only: a second owner cannot be added, and a role cannot be changed. An account cannot be deleted, and its mobile stays taken after deactivation. `maxUsers` is the placeholder of the `Trial` plan (20, Q-01). Checked in headless Chromium only |
| F-IDN-08 Account page | Implemented | The mobile number cannot be changed. Checked in headless Chromium only |
| F-IDN-09 Password reset by SMS code | Implemented | Needs the template `orak-reset-code` in the Kavenegar panel (SECURITY §2) and one real message before launch. Until then it can be tried with `Sms:FakeFile` (DEPLOYMENT §12) |

Steps S1 and S2 of the Shop pilot are complete. The site features of step S3 are done (F-SHP-12, F-PUB-05, F-SEO-01, F-SEO-05, F-DOM-04); production is installed (F-OPS-01) and backed up every night (F-OPS-02), with the open points of DEPLOYMENT §13. Step S4 is complete: F-SHP-04, F-SHP-05, F-PUB-06, F-SHP-06, F-SHP-07, F-SHP-08, F-SHP-11 and F-SHP-09 are done. Step S5 is under way: F-FRM-06, F-FND-10 and F-SHP-10 (SMS), F-SEO-03, F-SEO-04, F-SHP-13 and F-SHP-14 are done; F-OPS-03 and F-OPS-05 are done as far as they can be without the host. Left are a try of Zarinpal in its sandbox and the work on the host itself: log backups and a copy elsewhere, the watch task, one restore rehearsal.

## Sequencing rationale

1. **Isolation before features** (Phases 0–1): every later entity inherits the tested safety net.
2. **Bakery-first launch** (MVP-SCOPE §1): Cooking Teacher (Phase 13, R1.1) reuses the same engine and proves the vertical extension path.
3. **Vertical-independent core before verticals**: media → blocks → pages → publishing give both verticals the same engine; verticals then add entities + blocks + forms.
4. **Forms before verticals** because both verticals' requests reuse `FormSubmission`.
5. **Domains and PWA after the site works** on platform subdomains; they are additive.
6. **Subscription enforcement late**: limit *values* are unknown (Q-01); the mechanism is built early (F-SUB-01) and enforced once policy is decided.

## Dependencies on open questions

| Question | Needed by phase | Fallback |
|---|---|---|
| Q-07 platform domain | Phase 2 (staging) / 9 | Develop on `orak.localhost`; stage on any Linux/Windows VM |
| Q-06 TLS automation | Phase 9 | Manual cert flow (F-DOM-06) |
| Q-01, Q-02 plans & expiry | Phase 11 | Placeholder plan, A-16 behaviour behind config switch |
| Q-03 self-signup | none (post-MVP) | Super Admin provisions |
| Q-08 legal (incl. e-Namad) | Phase 12; start e-Namad application now — it gates Q-09 | Launch gate |
| Q-21 SMTP provider | Phase 6 (real sending) | Fake sender in tests; outbox queues |
| Q-23 (contract and e-Namad), Q-24, Q-26, Q-27 shop gateway, shipping, returns, domain | Shop pilot S3–S5 | Catalogue mode without online payment |
| Q-12 map provider | post-MVP | link-out only |
| Q-09/Q-11 gateway/push | post-MVP | Manual payments; no push |

## Risks

| ID | Risk | Likelihood/Impact | Mitigation | Checkpoint |
|---|---|---|---|---|
| R-01 | Blazor Server circuits unstable on Iranian networks | M/H | Spike F-FND-06 first; autosave; fall-back ADR to WASM+API | Phase 0 |
| R-02 | Tenant isolation defect | L/Critical | 3 layers, reflection tests, allow-listed bypasses, code review rule | every PR |
| R-03 | ACME/Let's Encrypt unreachable or slow from hosting/`.ir`, or renewals failing during international connectivity disruptions | M/M | Manual cert fallback; early test in staging; expiry alert at 21 days | Phase 2/9 |
| R-04 | Hosting restrictions (no reverse proxy / background services / SQL features) | M/H | Q-05 answered early; keep infra abstractions (`IFileStorage`, workers in CMS) | before Phase 2 |
| R-05 | Foreign dependency inadvertently loaded (fonts, CDN, NuGet restore blocked) | M/M | CSP tests, offline-restorable NuGet cache / internal mirror | Phase 0 |
| R-06 | Image library license/perf issue | L/M | License review in F-MED-02; swap behind interface | Phase 3 |
| R-07 | Scope creep of e-commerce into other verticals or beyond SHOP §1 | H/M | SHOP §9 exclusions; ADR-0008 and ADR-0015 boundary | continuous |
| R-08 | Persian typography/RTL regressions | M/M | RTL screenshot tests, logical CSS only | continuous |
| R-09 | Spam on public forms without reCAPTCHA | M/M | Layered defences; self-hosted captcha fallback feature if needed | Phase 6 + pilot |
| R-11 | Shop pilot misses the customer's date | H/H | Reduced scope, dated checkpoints, catalogue launch and ready-made shop as fallbacks | 3 and 14 Jan 2027 |
| R-12 | e-Namad or gateway contract late | H/H | Start in week 1; live catalogue by S3 so that there is a site to review; launch without payment | 27 Dec 2026, 18 Jan 2027 |
| R-13 | Payment defects: paid twice, paid but not recorded, oversold | M/Critical | ADR-0015 rules 6, 9, 10; F-SHP-06/08 tests; reconciliation worker; real low-value payment before launch | S4, S5 |
| R-10 | Limit values/policies not decided in time | M/M | Config-driven; defaults documented | Phase 11 |

## Working agreement for AI-assisted implementation

One feature id per session/PR · read [AGENTS.md](../../AGENTS.md) first · update the owning docs in the same PR · stop and ask when an open question (Q-xx) blocks the feature instead of choosing a default silently.
