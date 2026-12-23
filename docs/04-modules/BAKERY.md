# Module: Bakery

> **Project:** `Orak.Modules.Bakery` · **Schema:** `bakery` · **Enabled when:** `Tenant.Vertical = Bakery` ([ADR-0006](../02-architecture/adr/ADR-0006-one-vertical-per-tenant.md)).
> Entities: [DOMAIN-MODEL.md](../02-architecture/DOMAIN-MODEL.md) §3.6. Features/acceptance criteria: `F-BAK-*` in [FEATURES.md](../07-project-management/FEATURES.md). **No e-commerce:** no cart, checkout, payment, stock, price calculation ([ADR-0008](../02-architecture/adr/ADR-0008-requests-as-form-submissions.md)).

## 1. Scope

| Capability | Implementation |
|---|---|
| Business profile | `SiteSettings` (name, tagline, logo, phone/mobile, email, address, social) + About page blocks. No separate entity. |
| Product catalog & categories | `ProductCategory`, `Product` |
| Product details & galleries | `Product` fields + `ProductImage` (ordered, one cover) |
| Custom cake requests | `FormSubmission` type `CakeRequest` |
| Order request forms | `FormSubmission` type `OrderRequest` |
| Branches & business hours | `Branch`, `BranchOpeningHours` |

## 2. Public routes (Razor Pages, theme layout, SSR, cached)

| Route | Content | SEO |
|---|---|---|
| `/products` | Published categories + products grid; optional `?category={slug}`; pagination 24/page | title "محصولات {BusinessName}", canonical without paging params except `page`, `rel=prev/next` omitted (modern guidance), breadcrumbs JSON-LD |
| `/products/{slug}` | Gallery, name, description, ingredients, allergens, weight/servings, `PriceText`, related products (same category, ≤ 4), CTA buttons: "درخواست سفارش کیک سفارشی" (if `IsCustomizable`) and "ثبت درخواست سفارش" | `Product` JSON-LD **without** `offers` unless price is machine-readable (not in MVP); OG image = cover |
| `/branches` | Branch cards: address, phone, today's status ("باز است تا ۲۱:۰۰" computed in Asia/Tehran), weekly hours table, map links | `LocalBusiness`/`Bakery` JSON-LD with `openingHoursSpecification` per branch |
| `/cake-request`, `/order-request` | Pages with the corresponding form (module-rendered; also embeddable via blocks) | `noindex` not needed; normal |

Unpublished/archived items → 404. Disabled `FormSettings` type → route 404 and block renders nothing.

## 3. Admin (CMS) screens

Products list/edit, Categories, Branches (with hours editor: 7 rows Saturday→Friday, "closed" toggle, open/close time pickers, copy-to-all-days), Requests inbox filtered by type. Plan limits: `maxProducts`, `maxBranches` ([BUSINESS-MODEL.md](../01-product/BUSINESS-MODEL.md)).

## 4. Business rules

1. Category slug unique per tenant; product slug unique per tenant (not per category); changing a published slug creates a `Redirect` suggestion.
2. A `Product` must belong to a category. A category cannot be deleted while it has products (archive or move first).
3. A product shows publicly only if `Status = Published` **and** its category is `Published`.
4. `ProductImage`: max 12 per product; exactly one cover (first image becomes cover automatically); all media must belong to the same tenant and be `Ready`; alt text falls back to product name.
5. `PriceText` is free text, never parsed; may be empty ("تماس بگیرید" rendered if `ShowContactForPrice` is added later — not MVP).
6. Exactly one `Branch.IsMain` if any branch exists; the main branch's address/phone feed `ContactInfo` defaults when `SiteSettings` fields are blank.
7. `IsAvailable = false` keeps the product visible with an "unavailable" badge and no order CTA; it is a manual toggle, not stock (ADR-0008). `DietaryTags` are informational badges only.
8. Opening hours: one interval per day (no split shifts or holiday calendar in MVP); `IsClosed` days ignore times; `OpensAt < ClosesAt` (overnight hours not supported in MVP — documented limitation). Holiday closures are announced with the site announcement bar (F-CNT-15).
9. "Open now" is computed server-side in `Asia/Tehran` at render; cached pages therefore include a "today" note computed at render time with a **short TTL (≤ 5 min) for branch pages** or the status text is filled by a tiny JS enhancement. Decision at F-BAK-05: prefer JS enhancement with server-rendered weekly table (cache-friendly).

## 5. Request forms

Common fields (fixed columns): `FullName` (required, 2–100), `Mobile` (required, `09xxxxxxxxx`), `Email?`, `Message?` (≤ 1000). Consent checkbox text (privacy) displayed if tenant has a privacy page (Q-08).

### 5.1 `CakeRequest` payload (validated by `CakeRequestSchema`)
| Field | Rules |
|---|---|
| `occasion` | enum-like text: `Birthday`, `Wedding`, `Engagement`, `Anniversary`, `Corporate`, `Other` (labels in resx) |
| `desiredDate` | required, Jalali input → stored as `DateOnly` (Gregorian) ; must be ≥ today + `MinLeadDays` (tenant setting in `FormSettings`, default 2 — **default value is a technical default**, owner-adjustable) |
| `servings` | integer 1–500 |
| `flavorPreference` | text ≤ 200 |
| `designNotes` | text ≤ 1500 |
| `branchId?` | must be a published branch of the tenant |
| `deliveryOrPickup` | `Pickup` or `Delivery`; delivery address text if `Delivery` |
| `desiredTimeText?` | text ≤ 50 (e.g. "عصر", "۱۸ تا ۲۰"); free text, no slot logic |
| `budgetText?` | text ≤ 100; informational, never parsed (A-07) |

> **Visitor image upload is out of MVP** (abuse/storage risk), so the payload has no reference-image field; visitors describe the design in text or the owner follows up by messenger. Revisit post-MVP.

### 5.2 `OrderRequest` payload (`OrderRequestSchema`)
`items[]`: `{ productId?, nameText, quantityText }` (1–20 lines; `productId` optional for free-text items; if present must be a published product of the tenant — `RelatedEntityType=Product`, `RelatedEntityId` = first product when single), `desiredDate`, `deliveryOrPickup`, `address?`, `branchId?`.
Product detail pages pre-fill one line via query `?product={slug}`.

### 5.3 After submission
Visitor sees success message (tenant-configurable in `FormSettings`) with `ReferenceCode`; when the site settings have a messenger (F-CNT-14), the success view also shows "ارسال عکس نمونه در {messenger}" with the reference code to quote, which replaces visitor image upload (§5.1 note); submission stored `New`; outbox SMS to `SiteSettings.NotificationMobile` (if `NotifyBySms`) and email to `SiteSettings.NotificationEmail` (if `NotifyByEmail`); CMS inbox badge. No automatic confirmation SMS/email to the visitor in MVP.

## 6. Blocks provided

`ProductGrid`, `ProductCategoryList`, `BranchList`, `OpeningHours`, `CakeRequestForm`, `OrderRequestForm` — specs in [BLOCK-SYSTEM.md](../03-design/BLOCK-SYSTEM.md) §2.

## 7. Starter template (`BakeryVerticalTemplate : IVerticalTemplate`)

Pages: Home (Hero, FeaturedProducts, ImageText "درباره ما", OpeningHours, CallToAction → cake request), About, Contact; Menus: header (خانه، محصولات، شعبه‌ها، درباره ما، تماس)، footer; sample categories (e.g. کیک، شیرینی، نان) as **Draft** with placeholder text clearly marked, no copyrighted images; `FormSettings` all enabled; theme `orak-bakery`.

## 8. Out of scope here

Online payment, delivery fee calculation, stock/availability by date, product variants/sizes/options, customer accounts, loyalty, reviews, nutrition tables, multi-currency, scheduling capacity per day.
