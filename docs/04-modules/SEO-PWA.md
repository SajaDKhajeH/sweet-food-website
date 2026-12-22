# SEO and PWA

> **Module placement:** SEO is built in `Orak.Web.Public` (`SeoModel`, `StructuredData`, `SearchEngineFiles`) from what the readers of the modules return. Features: `F-SEO-*`, `F-PWA-*`. Design budgets: [DESIGN-SYSTEM.md](../03-design/DESIGN-SYSTEM.md) §6.

## 1. SEO

### 1.1 Per-page head (public)
Rendered by a single `_SeoHead` partial from an `SeoModel`:
- `<title>`: `{page SeoTitle or Title} | {BusinessName}` (≤ ~60 chars guideline shown in CMS counters); fallback chain: page/entity SEO → `SiteSettings.DefaultSeoTitle` → `BusinessName`.
- `<meta name="description">`: page/entity SEO description → default → empty (not duplicated across pages).
- `<link rel="canonical">`: absolute URL on the tenant's **primary** domain; paging/filter params normalized; `CanonicalUrl` override allowed (validated same-tenant host or absolute https URL).
- Open Graph + Twitter card: `og:title|description|image|type|url|locale=fa_IR|site_name`; image = chosen OG image, else cover/logo (1200×630 variant `og` generated on demand from `lg`; fallback to `lg`).
- `robots`: `noindex` when page `NoIndex`, preview, 404, tenant `PendingSetup`; platform subdomain responds `noindex` once a custom primary domain is active (avoid duplicate content).
- `<html lang="fa" dir="rtl">`. No `hreflang` (single language).

### 1.2 Sitemap and robots
- `/sitemap.xml` per host (primary domain only; other hosts redirect): home, published standard pages (`ShowInSitemap` and not `NoIndex`), published products/categories (Bakery), instructor/courses/categories (Cooking), products/categories/pages (Shop), branches page. `lastmod` from `UpdatedAt`. Max 50 000 URLs (far above plan limits). Made for each request until the output cache exists (F-PUB-04); then cached per tenant, invalidated by publish/entity-change tags.
- `/robots.txt` generated: `User-agent: *`, `Allow: /`, `Disallow: /__preview/`, `Disallow: /forms/`, `Sitemap: https://{primary}/sitemap.xml`; for `PendingSetup` → `Disallow: /` and no sitemap. A non-primary host answers both with its 301 like any other page: a `Disallow` there would hide the redirects from search engines. Cart, checkout and order pages are kept out by `noindex`, which a crawler must be able to read, so they are not listed here.

### 1.3 Structured data (JSON-LD, generated server-side)
| Where | Type |
|---|---|
| Home / contact | `LocalBusiness` (bakery tenants: `Bakery`; teacher: `Organization`+`Person`) with name, logo, address, telephone, geo (if set), `sameAs` social links, `openingHoursSpecification` (from main branch) |
| Product page | `Product` (name, image[], description, category) — **no `offers`** for Bakery |
| Shop pages | `Product` with `Offer`, `Store`, `BreadcrumbList` ([SHOP.md](SHOP.md) §6) |
| Course page | `Course` (name, description, provider) |
| Instructor | `Person` |
| Pages with Faq block | `FAQPage` |
| Module list/detail pages | `BreadcrumbList` |
Only properties that exist in tenant data are emitted; no fabricated ratings/prices. Validate with unit tests against schema expectations.

### 1.4 URLs and redirects
Unicode slugs allowed (A-12), emitted percent-encoded in `href`/sitemap and shown decoded in CMS. Trailing slash policy: **no trailing slash**; `/x/` → 301 `/x`. Lower-case Latin only enforced in generated slugs. HTTP → HTTPS and non-primary host → primary: 301. Changing the slug of something that is or was published creates a `Redirect` row (no cycles; chains collapsed). It is looked up only when nothing is found at an address, so a page always wins over a redirect. 404 page: themed, `noindex`, links home, HTTP 404.

### 1.5 Performance as SEO
Budgets in the design system; SSR HTML; image `srcset`; cache headers (`ETag`/`Last-Modified` for pages through output cache + conditional GET); compression (Brotli/gzip).

## 2. PWA

Goal: public site is **installable** and **degrades gracefully offline**. Push notifications are *not* in MVP (Q-11). **MVP ships §2.1 only** (manifest and icons, F-PWA-01/02); §2.2 service worker, the offline page and §2.3 install hint (F-PWA-03/04/05) were moved post-MVP on 2026-12-14 and stay specified here for when they are built.

### 2.1 Manifest — `GET /manifest.webmanifest` (dynamic per tenant host)
`name` = BusinessName, `short_name` = trimmed (≤ 12), `description`, `lang: "fa"`, `dir: "rtl"`, `start_url: "/?source=pwa"`, `scope: "/"`, `display: "standalone"`, `theme_color` = `--color-primary`, `background_color` = `--color-bg`, `icons`: 192, 512 and maskable 512 PNGs generated from the tenant logo (centered on `--color-primary`/white background if non-square; fallback to generated monogram icon when no logo). Cached 1 h; invalidated on settings/theme change. Icons served via `/media/{id}/icon-192|icon-512|icon-512-maskable` variants created on logo change (`MediaVariant`).

### 2.2 Service worker — `GET /sw.js` (per host, `Service-Worker-Allowed: /`)
Static template with tenant-specific cache version `tenantId+assetsHash` injected server-side (served `Cache-Control: no-cache`).
- Precache: `/offline`, theme CSS (`/theme.css?v=`), JS bundle, fonts, logo.
- Strategies: **navigation** → network-first with 3 s timeout → fallback to cached page copy (last visited pages, max 30 entries LRU) → fallback `/offline`; **images (`/media/*`)** → cache-first, max 100 entries / ~30 MB, expiration 30 days; **static assets** → stale-while-revalidate; **POST/forms** → never cached, bypass; **`/__preview`, `/health`, `/internal`** bypass.
- Update: new SW `skipWaiting` + `clientsClaim` is *not* used blindly; on update the page shows no UI in MVP — new version activates when all tabs close (safe default).
- `/offline`: themed static page with business name, phone number, address (from last cached `SiteSettings` snapshot embedded at SW install) and "no connection" message.
- Form submissions offline: show a clear failure message with phone number; **no background sync** in MVP.
- Registration script is inline-free (`/static/pwa.js`, CSP-safe); registers only on HTTPS.

### 2.3 Install UX
Public site: no intrusive banner in MVP; browsers' native install prompt works. Optional small "افزودن به صفحه اصلی" hint in footer (JS, shown only on `beforeinstallprompt`, dismissible, remembered in `localStorage`) — F-PWA-05. CMS itself is **not** a PWA in MVP.

### 2.4 Constraints
- SW scope per host; each custom domain/subdomain is its own origin → independent installs.
- Changing primary domain means a new origin; existing installs on the old host keep working through redirect behaviour until reinstalled (documented to owners).
- Cached pages can be stale up to the network-first fallback; acceptable.
- Lighthouse PWA/installability checks are part of acceptance ([MVP-SCOPE.md](../01-product/MVP-SCOPE.md) §5).

## 3. Unresolved
Push notifications (Q-11); interactive map (Q-12); analytics (post-MVP, self-hosted candidate).
