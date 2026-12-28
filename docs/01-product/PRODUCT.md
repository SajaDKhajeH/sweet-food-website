# Product: ORAK Web Platform

> **Owner of:** product vision, personas, capabilities overview, **the register of assumptions (A-xx) and open questions (Q-xx)**. Scope boundaries are in [MVP-SCOPE.md](MVP-SCOPE.md); entity names in [DOMAIN-MODEL.md](../02-architecture/DOMAIN-MODEL.md).

## 1. Vision

A multi-tenant SaaS that lets small Iranian businesses launch and run a professional, fast, SEO-friendly, installable (PWA) website through a central CMS — without developers. Each customer ("tenant") gets an isolated CMS, a themed public site on a platform subdomain or their own domain, and vertical-specific features. First verticals: **Bakery** and **Cooking Teacher**; since 2026-12-22 also **Shop**, piloted first with a fabric seller ([ADR-0015](../02-architecture/adr/ADR-0015-shop-vertical-and-online-payment.md)).

## 2. Personas

| Persona | Role in system | Goals |
|---|---|---|
| **Platform Operator** | `SuperAdmin` | Provision/suspend tenants, manage plans/subscriptions, domains, monitor platform health, support tenants |
| **Business Owner** (bakery owner / cooking teacher) | `TenantOwner` | Present business online, manage catalog/courses, receive and handle requests, control domain/subscription |
| **Staff / Editor** | `TenantEditor` | Day-to-day content, products/courses, handle requests |
| **Visitor** | anonymous | Browse on mobile, find info/hours/location, send a cake/order request or register for a course |

Typical visitor device: mid/low-end Android on mobile data in Iran — performance, small payloads and offline tolerance matter.

## 3. Capability map

| Area | Capabilities | Detail doc |
|---|---|---|
| Platform | tenants, plans, subscriptions, audit, Super Admin console | [BUSINESS-MODEL.md](BUSINESS-MODEL.md), [MULTITENANCY.md](../02-architecture/MULTITENANCY.md) |
| Domains | platform subdomain, custom domain, verification, TLS | [DOMAIN-MANAGEMENT.md](../04-modules/DOMAIN-MANAGEMENT.md) |
| Identity | login, roles, user management | [SECURITY.md](../02-architecture/SECURITY.md) |
| Content | pages, block builder, menus, redirects, site settings | [BLOCK-SYSTEM.md](../03-design/BLOCK-SYSTEM.md), [CMS-UX.md](../03-design/CMS-UX.md) |
| Look & feel | themes, design tokens, logo/colors | [DESIGN-SYSTEM.md](../03-design/DESIGN-SYSTEM.md) |
| Media | upload, variants, library, alt text | [ADR-0009](../02-architecture/adr/ADR-0009-media-storage-behind-abstraction.md) |
| Forms | submissions inbox, workflow, notifications | [ADR-0008](../02-architecture/adr/ADR-0008-requests-as-form-submissions.md) |
| Bakery | profile, catalog, galleries, cake/order requests, branches/hours | [BAKERY.md](../04-modules/BAKERY.md) |
| Cooking Teacher | instructor, courses, curriculum, registration requests | [COOKING-TEACHER.md](../04-modules/COOKING-TEACHER.md) |
| Shop (for fabric, for clothing, or for other goods) | products by metre or piece, clothes in sizes with size charts and sewing to measure, cart, guest checkout, online payment, orders | [SHOP.md](../04-modules/SHOP.md) |
| SEO / PWA | meta, sitemap, structured data, manifest, service worker | [SEO-PWA.md](../04-modules/SEO-PWA.md) |

Full feature list with IDs and acceptance criteria: [FEATURES.md](../07-project-management/FEATURES.md). Delivery order: [ROADMAP.md](../07-project-management/ROADMAP.md).

## 4. Product principles

1. **Tenant safety first** — isolation is never traded for speed of delivery.
2. **Simple for non-technical users** — Persian UI, guided setup, sensible starter content per vertical.
3. **Fast by default** — SSR, cached, optimized images, no client framework on public pages.
4. **Requests, not orders** — we capture leads; we do not process payments or inventory. The one exception is the Shop vertical (ADR-0015).
5. **Constrained flexibility** — blocks + theme tokens give variety without letting tenants break their site or the platform (no custom CSS/JS in MVP).
6. **Iran-ready** — RTL, Jalali, self-hosted assets, local integrations, no dependence on blocked foreign services.

## Assumptions and Open Questions

> This is the **single register**. Other docs reference IDs. When a question is resolved, update it here, then update the dependent docs. Assumptions are what the docs currently *build on*; they are not confirmed business facts.

### Assumptions (A-xx)

| ID | Assumption | Impact if wrong |
|---|---|---|
| A-01 | MVP UI and default content are **Persian (fa-IR), RTL only** (pending Q-04). Strings are still externalized. | Add language switch + LTR layout support |
| A-02 | Dates are **entered and displayed in Jalali**, stored in UTC. | Small: formatter/picker swap |
| A-03 | **One vertical per tenant**; immutable ([ADR-0006](../02-architecture/adr/ADR-0006-one-vertical-per-tenant.md)). | `Vertical` becomes a set; module enablement table |
| A-04 | A Cooking Teacher tenant has **one instructor** (`InstructorProfile` 1:1). | Instructor becomes a list; course↔instructor link |
| A-05 | A user belongs to **exactly one tenant** (SuperAdmin to none). | Membership table, tenant switcher in CMS |
| A-06 | CMS login identifier is the user's **mobile number + password**; email optional. Self-service password reset via **SMS OTP** is in MVP ([ADR-0013](../02-architecture/adr/ADR-0013-sms-notifications-and-otp.md)); OTP login and 2FA are post-MVP. | Auth flow + SMS dependency |
| A-07 | In Bakery and Cooking Teacher, **prices are informational text** (`PriceText`); no calculation, cart, or payment. The Shop vertical has real prices (ADR-0015). | Would require commerce features there too |
| A-08 | In MVP the **Super Admin provisions tenants** (no public self-signup) — pending Q-03. | Public signup funnel, abuse controls, onboarding wizard |
| A-09 | Tenants **bring their own domains**; the platform does not sell/register domains. | Registrar integration |
| A-10 | Subscription lifecycle is **manually managed by Super Admin** first (`SubscriptionPayment.Method=Manual`); gateway automation comes after Q-09 is resolved. | Billing phase scope |
| A-11 | MVP runs **one instance per app**, single region, in-memory caches. | Distributed cache, shared storage, sticky sessions |
| A-12 | **Unicode (Persian) slugs allowed** in URLs. | Latin-only slug generator + transliteration |
| A-13 | Uploads: images only (JPEG/PNG/WebP), **max 10 MB** each. | Config value only |
| A-14 | CMS editors **auto-save drafts** (page editor every ~15 s and on blur). | UX/implementation detail |
| A-15 | New-submission notification = **in-CMS inbox badge + SMS to the owner's notification mobile (default on) + optional email** ([ADR-0013](../02-architecture/adr/ADR-0013-sms-notifications-and-otp.md)). | Notification channel work |
| A-16 | An **expired subscription** keeps the public site online and puts the CMS in read-only mode until renewed (pending Q-02). | Enforcement logic |
| A-17 | Target availability **99.5 %** monthly; **RPO 24 h, RTO 4 h** for MVP. | Backup/infra cost |
| A-18 | Platform name/brand is "ORAK"; tenants are **not white-labelled** beyond their own logo/colors (a small "Powered by ORAK" footer link is included, whose text and address the SuperAdmin sets for all sites, F-PLT-14; removal = plan-gated, TBD). | Branding rules |
| A-19 | Shop: **stock is counted per colour**, the price is the same for all colours of a product. To confirm with the fabric customer. | Price moves from product to variant |
| A-20 | Shop: fabric is sold **by the metre with a minimum and a step** set per product (technical default 1 m and 0.5 m). To confirm with the customer. | Config values only |
| A-21 | Shop: buyers can order **as guests**; signing in by mobile number and SMS code is optional and gives them their orders and saved addresses. Changed by the product owner on 2026-12-23 (before: no accounts). | Sessions on the public app ([ADR-0019](../02-architecture/adr/ADR-0019-buyer-sign-in.md)) |
| A-22 | Shop: every tenant has **its own gateway contract**; ORAK never holds buyers' money. | Settlement, legal and accounting scope |
| A-23 | Studio: a private link opens with an **SMS code to the number of the request** and ends after **7 days** unless the studio says otherwise. Not confirmed by the product owner. | Setting; without the code the number over the film proves nothing |
| A-24 | Studio: requests are followed up **in our panel** and also sent to the automation system, once that has the endpoint of [STUDIO.md](../04-modules/STUDIO.md) §6. Not confirmed. | Where the staff works |
| A-25 | Studio: films may lie **on our server** (MP4, 500 MB each, 20 GB per studio) or at a video service. Not confirmed. | Disk and line of the server |
| A-26 | Clothing shop: the **example numbers of a size chart** are those of European patterns for women. Every shop compares them with its own clothes. Not confirmed. | Texts and an example only |
| A-27 | Clothing shop: the measures for sewing are asked at the checkout. A surcharge and a deposit exist since F-SHP-54, asked for by the product owner on 2026-12-24, with the percentage set by each shop; that the deposit covers **only the sewn lines**, that the shop may **keep a part** when such an order is cancelled, and that the rest may be paid at any time are ours, not confirmed. | Price rules of the checkout, refunds |
| A-28 | Clothing shop: whoever leaves a number for a sold-out size gets **one** SMS, everybody at once, and is forgotten after 90 days at the latest. The shop pays for the SMS; on by default. Not confirmed. | Cost of SMS, personal data |
| A-29 | Instalments: the card gateway stays required and is the first choice; the buyer pays no extra price for instalments; the money of a cancelled or returned order goes back in the panel of SnappPay or Digipay and not by us (ADR-0028). Not confirmed. | Checkout, refunds |
| A-30 | Reviews: only of buyers of the very product, all read by the staff before they are published, from delivery or 7 days after sending on, on by default. Choices PR-01 to PR-06 of [PRODUCT-REVIEWS-PLAN.md](../07-project-management/PRODUCT-REVIEWS-PLAN.md) §7. Not confirmed. | Trust in the shop, work of the staff |

### Open questions (Q-xx)

| ID | Question | Blocks | Default until answered |
|---|---|---|---|
| Q-01 | **Plans, pricing, quotas, trial length**: which tiers, what limits (pages, products/courses, storage, users, custom domain)? | F-SUB-xx limit values | Limit *dimensions* defined in [BUSINESS-MODEL.md](BUSINESS-MODEL.md); values configurable, seeded with a single "Trial" plan with placeholder values |
| Q-02 | What happens when a subscription expires/`PastDue` — site offline, banner, read-only CMS, grace period? | F-SUB-04 | A-16 |
| Q-03 | **Self-signup** vs Super-Admin-provisioned tenants? | F-PLT-xx onboarding scope | A-08 |
| Q-04 | **Persian-only** or bilingual (e.g. fa + en)? | i18n scope | A-01 |
| Q-05 | **Answered 2026-12-22:** the product owner's own Windows server with IIS and SQL Server, the same one that is used for testing. ([ADR-0017](../02-architecture/adr/ADR-0017-windows-iis-host-and-kavenegar.md)) | – | – |
| Q-06 | **TLS automation for custom domains** feasible in the hosting environment? | F-DOM-05 | Manual provisioning fallback ([ADR-0010](../02-architecture/adr/ADR-0010-custom-domain-tls-via-reverse-proxy.md)) |
| Q-07 | **Platform domain name** (for `{slug}.{platform-domain}` and `cms.{platform-domain}`) | Config, TLS, cookies | Placeholder `{platform-domain}`; local dev uses `orak.localhost` |
| Q-08 | **Legal/regulatory**: e-Namad (also a prerequisite for any Iranian payment gateway, Q-09 — start the application early, it takes weeks), privacy policy and terms, data protection obligations, content liability, tax/invoice requirements for subscription | Launch gate | Templates for privacy/terms pages are in scope; wording is the owner's responsibility |
| Q-09 | **Payment gateway** for subscription billing (a licensed Iranian PSP; requires e-Namad, see Q-08) | F-SUB gateway integration | Manual payments (A-10) |
| Q-10 | **Answered 2026-12-22:** Kavenegar. Open: the sender line, if one is used, and approval of the message templates ([SHOP.md](../04-modules/SHOP.md) §10). ([ADR-0017](../02-architecture/adr/ADR-0017-windows-iis-host-and-kavenegar.md)) | – | – |
| Q-11 | **PWA push notifications**: FCM/web-push may be unreliable in Iran — required in MVP or not? | F-PWA push | Not in MVP; installable + offline only |
| Q-12 | **Map provider**: Neshan or Balad (or static link-only)? Needs API key/terms. | Map block | Map block shows address + "open in map app" deep links (geo:/Neshan/Balad URL); embedded interactive map deferred |
| Q-13 | Do tenants need a **Gregorian** date option? | none now | No |
| Q-14 | **More roles** (e.g. read-only viewer, per-module permissions), user count per tenant? | Authorization matrix | Three roles only |
| Q-15 | **Retention** of form submissions and logs; right-to-delete handling | F-FRM retention job | Keep until tenant deletes; logs 30 days |
| Q-16 | May tenants show **prices** at all on courses/products? (assumed yes as text) | none | A-07 |
| Q-17 | **Single vs multiple instructors**, **multiple verticals per tenant** (see A-03/A-04) | Data model | A-03, A-04 |
| Q-18 | Expected **scale**: tenants at 12 and 36 months, peak traffic | Capacity planning | Plan for ~500 tenants, ~50 req/s peak |
| Q-19 | Tenant **data export / termination** policy | F-OPS export | Super Admin runs a manual export script |
| Q-20 | Is **WhatsApp/Telegram/Eitaa/Rubika** click-to-chat a required contact method? | Block props only | Supported as social links and `ContactInfo` block links |
| Q-21 | **Email delivery**: SMTP provider usable from the hosting environment? | Notifications | Outbox retries; failures visible in CMS |
| Q-22 | Support model / who onboards tenants and writes initial content? | Seed templates scope | Seeded starter content per vertical |
| Q-23 | **Shop payment gateway** of the fabric customer. **Provider answered 2026-12-22: Zarinpal.** Open: does the customer already have a contract, and do they have **e-Namad**? Sources conflict on which must come first (gateway or e-Namad), so ask the provider directly. | Switching on online ordering | Fake gateway; the shop runs in catalogue mode |
| Q-24 | **Shipping**: methods, prices, free above an amount, cities served? | Data only; F-SHP-05 is built for flat prices | Flat price per method, entered by the owner |
| Q-25 | **Tax and invoices** for shop orders (VAT, official invoice)? | none now | Prices are final; no tax line; a packing slip, not an invoice |
| Q-26 | **Returns policy** for fabric cut to length, and the text of the terms page | Publishing the legal pages, therefore online ordering | Placeholder drafts, not publishable as they are |
| Q-27 | **Domain** of the fabric shop: registered, and in whose name? | Pilot go-live, e-Namad, gateway | Platform subdomain on staging |
| Q-28 | **Metres per garment, size and pattern** in the length guide: who confirms them, a tailor or the seller? | Relying on the guide in real sales | Estimates of the designer ([METRE-PICKER](../03-design/METRE-PICKER.md) §6), changeable in the panel, called "about" on the site |
| Q-29 | Clothing shop: may a garment **sewn to measure be sent back**? The sample text says no, except for a defect. | The text of the page "returns" | The shop writes its own rule before it publishes the page |
| Q-30 | **SnappPay and Digipay** of the fabric customer (asked for by the product owner on 2026-12-27): are there contracts, and who registers the address of the server and asks for a test account? Both want an active e-Namad. | Switching the two on (F-SHP-65, F-SHP-66) | Off in every shop; the card works without them |
