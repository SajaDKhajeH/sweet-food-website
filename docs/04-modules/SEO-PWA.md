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

Goal: public site is **installable** and **degrades gracefully offline**. Push notifications are *not* in MVP (Q-11). **Built before launch: §2.1 and §2.3** (F-PWA-01, 02, 05; the product owner moved the install hint forward on 2026-12-23). §2.2 service worker and the offline page (F-PWA-03, 04) come after launch and stay specified here. Installing does not need them: Chrome dropped that condition (tried with Chromium 159), an iPhone never had it.

### 2.1 Manifest and icons
**`GET /manifest.webmanifest`** (`WebManifest`), per tenant host: `name` = BusinessName, `description` = default SEO description or tagline, `lang: "fa"`, `dir: "rtl"`, `id`, `start_url` and `scope` = `/`, `display: "standalone"`, `theme_color` = `--color-primary`, `background_color` = white, `icons`. No `short_name`: a phone cuts a long name itself, and a name cut by rule would often leave only the word for "shop". Browsers keep it for 1 hour. A site in `PendingSetup` does not link to it. The page also names the title (`apple-mobile-web-app-title`) and the icon (`apple-touch-icon`) for an iPhone.

**`GET /app-icon/{name}`** (`AppIcon`, drawn by `IAppIconPainter` in the Media module): `192.png` and `512.png` with round corners, `512-maskable.png` for Android, `180.png` for an iPhone. Other names are not found.
- **A logo that is about square** (up to 3:2, the same rule as for the icon of the tab) stands on its own background colour if all four corners have one, and on white otherwise. The empty margins of the file are left out. In the maskable icon it stays inside the circle that every phone keeps.
- **Without such a logo** it is the first letter of the name in white on `--color-primary`. A long logo cannot be read at that size, so it counts as none. The letters are those of Vazirmatn Bold (OFL), kept in the module, because a server may have no Persian font.
- They are drawn when asked for and not stored: the letter belongs to no image, and nothing has to be redone for logos that were uploaded before. The page cache keeps them; the address holds the id of the logo, or the colour and the letter, so a change is seen at once.

### 2.2 Service worker — `GET /sw.js` (per host, `Service-Worker-Allowed: /`)
Static template with tenant-specific cache version `tenantId+assetsHash` injected server-side (served `Cache-Control: no-cache`).
- Precache: `/offline`, theme CSS (`/theme.css?v=`), JS bundle, fonts, logo.
- Strategies: **navigation** → network-first with 3 s timeout → fallback to cached page copy (last visited pages, max 30 entries LRU) → fallback `/offline`; **images (`/media/*`)** → cache-first, max 100 entries / ~30 MB, expiration 30 days; **static assets** → stale-while-revalidate; **POST/forms** → never cached, bypass; **`/__preview`, `/health`, `/internal`** bypass.
- Update: new SW `skipWaiting` + `clientsClaim` is *not* used blindly; on update the page shows no UI in MVP — new version activates when all tabs close (safe default).
- `/offline`: themed static page with business name, phone number, address (from last cached `SiteSettings` snapshot embedded at SW install) and "no connection" message.
- Form submissions offline: show a clear failure message with phone number; **no background sync** in MVP.
- Registration script is inline-free (`/static/pwa.js`, CSP-safe); registers only on HTTPS.

### 2.3 Install UX
A small bar at the bottom of a phone (`_InstallHint`, `js/install.js`, F-PWA-05), hidden in the HTML and shown by the script:
- **When:** on the home page, the lists and the pages of text, from the third such page on. Never on a product, in the cart, the checkout or an order: that place belongs to the button of the purchase. Not on a wide screen, where browsers offer it themselves, and not in the installed site.
- **Android** (and every browser that sends `beforeinstallprompt`): one sentence and the button «نصب», which opens the question of the browser. On every page of the shop the script keeps the browser from showing its own bar.
- **iPhone:** there is no button to offer, so the bar tells the two steps: Share, then "Add to Home Screen". Not in the browser inside another app, which cannot do it.
- **Closed or answered once, it does not come back.** `localStorage` remembers that and the number of pages; without storage nothing is shown.

The CMS itself is **not** a PWA.

### 2.4 Constraints
- SW scope per host; each custom domain/subdomain is its own origin → independent installs.
- Changing primary domain means a new origin; existing installs on the old host keep working through redirect behaviour until reinstalled (documented to owners).
- An installed site has no address bar and no reload button, and a payment leaves it for the pages of the bank and comes back. That has to be tried on real phones (RQ-32).
- Cached pages can be stale up to the network-first fallback; acceptable.
- Lighthouse PWA/installability checks are part of acceptance ([MVP-SCOPE.md](../01-product/MVP-SCOPE.md) §5).

## 3. Unresolved
Push notifications (Q-11); interactive map (Q-12); analytics (post-MVP, self-hosted candidate).
