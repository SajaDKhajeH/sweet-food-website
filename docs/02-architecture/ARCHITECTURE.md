# Architecture

> **Owner of:** solution/project structure, module dependency rules, runtime topology, request pipelines, cross-cutting technical choices. Decisions are justified in [ADRs](adr/). Entity names: [DOMAIN-MODEL.md](DOMAIN-MODEL.md).

## 1. Stack (fixed)

| Concern | Choice |
|---|---|
| Runtime | .NET 10 LTS, C# 14 |
| Public sites | ASP.NET Core Razor Pages, server-side rendered, minimal JS |
| CMS + Super Admin | Blazor Web App, global InteractiveServer ([ADR-0011](adr/ADR-0011-blazor-interactive-server-for-cms.md)), MudBlazor |
| DB / ORM | SQL Server, EF Core 10 (code-first migrations) |
| Auth | ASP.NET Core Identity (cookie auth, CMS host only) |
| Logging | Serilog (structured, file sink; console in dev) |
| Tests | xUnit, Shouldly, Testcontainers (SQL Server), bUnit, Playwright, NetArchTest |
| Images | SkiaSharp ([ADR-0016](adr/ADR-0016-image-processing.md)) |
| HTML sanitization | HtmlSanitizer (Ganss.Xss) |
| Email | MailKit via `IEmailSender` (SMTP provider TBD) |
| SMS | `ISmsSender` with one adapter for Kavenegar ([ADR-0017](adr/ADR-0017-windows-iis-host-and-kavenegar.md)) ([ADR-0013](adr/ADR-0013-sms-notifications-and-otp.md)) |

No other framework dependencies without an ADR (no MediatR, AutoMapper, FluentValidation, Hangfire — see [ADR-0012](adr/ADR-0012-plain-application-services.md)).

## 2. Runtime topology

```mermaid
flowchart LR
  V[Visitor browser] -->|"{slug}.{platform-domain} or custom domain"| P[Reverse proxy / TLS]
  E[Editor browser] -->|cms.{platform-domain}| P
  P --> PUB[Orak.Web.Public<br/>Razor Pages SSR]
  P --> CMS[Orak.Web.Cms<br/>Blazor Web App]
  PUB --> DB[(SQL Server)]
  CMS --> DB
  PUB --> FS[(Media storage root)]
  CMS --> FS
  CMS -.signed preview token.-> PUB
```

- Single region, single instance per app in MVP (A-11). In-memory caches (domain resolution, output cache) are therefore safe. The kept data of the pages can live in Redis ([ADR-0022](adr/ADR-0022-kept-data-in-memory-or-redis.md)); the page cache, the rate limits and the codes of sign-in cannot yet, so multiple instances still require an ADR.
- Production is one Windows server where IIS hosts both apps directly, without a separate reverse proxy ([ADR-0017](adr/ADR-0017-windows-iis-host-and-kavenegar.md)).

## 3. Solution layout

Solution name: `OrakWebPlatform.sln`. Root namespace `Orak`.

```
/
├─ AGENTS.md
├─ README.md
├─ docs/
├─ deploy/                        # environment provisioning scripts
├─ src/
│  ├─ Common.Web/                 # not a project: host composition compiled into both web apps
│  ├─ Orak.SharedKernel/          # base types, ITenantOwned, ITenantContext, Result<T>, Error, authorization matrix, clock, slug/phone/digit helpers
│  ├─ Orak.Persistence/           # OrakDbContext, tenancy filters/interceptors, migrations, Data Protection key store
│  ├─ Orak.Modules.Platform/      # Tenant, TenantDomain, Plan, Subscription(+Payment), AuditLog, provisioning, domain resolution
│  ├─ Orak.Modules.Identity/      # ApplicationUser/Role, auth services, user management
│  ├─ Orak.Modules.Content/       # SiteSettings, Page(+Version), Menu, Redirect, block registry, theme catalogue, SEO, sitemap
│  ├─ Orak.Modules.Media/         # MediaAsset/Variant/Usage, IFileStorage, image processing
│  ├─ Orak.Modules.Forms/         # FormSubmission, notes, FormSettings, outbox, anti-spam
│  ├─ Orak.Modules.Bakery/        # Products, categories, branches, hours, bakery block definitions + submission schemas
│  ├─ Orak.Modules.CookingTeacher/# Instructor, specialties, courses, curriculum, block definitions + submission schema
│  ├─ Orak.Modules.Shop/          # Shop catalogue, orders, payments, IPaymentGateway and its adapter (ADR-0015)
│  ├─ Orak.Modules.Studio/        # Studio: services, works, films, requests, private links, automation system (ADR-0023)
│  ├─ Orak.Web.Public/            # Razor Pages, view components for blocks, middleware, themes (wwwroot), PWA endpoints
│  └─ Orak.Web.Cms/               # Blazor app: tenant CMS (/), Super Admin (/platform), editors for blocks
└─ tests/
   ├─ Orak.UnitTests/
   ├─ Orak.IntegrationTests/      # Testcontainers SQL Server; includes TenantIsolation suite
   ├─ Orak.ArchitectureTests/
   ├─ Orak.ComponentTests/        # bUnit for CMS components
   └─ Orak.E2ETests/              # Playwright
```

Inside each module project (no further projects per layer):

```
Domain/          entities, enums, value objects, domain methods
Services/        application services (+ interfaces used cross-module), DTOs
Persistence/     IEntityTypeConfiguration<T> classes (picked up by assembly scan)
Blocks/          (Content, Bakery, CookingTeacher) IBlockDefinition implementations
Resources/       .resx for module-owned strings
ModuleRegistration.cs   AddXxxModule(IServiceCollection)
```

`Orak.Persistence` does not reference modules. Each module's `ModuleRegistration` contributes its configuration assembly; the host passes the list to `AddOrakPersistence(params Assembly[])`, which calls `ApplyConfigurationsFromAssembly` for each. Modules use `OrakDbContext` via `DbSet<T> Set<T>()` (no per-entity `DbSet` properties).

`Common.Web` holds what both hosts must do identically (logging, options validation, health checks, error page, culture, shared strings). It is linked source so that the project set and its reference matrix stay as listed here. Both SMS senders live in `Orak.Modules.Forms/Sms`.

### 3.1 Allowed project references

| Project | May reference |
|---|---|
| SharedKernel | — |
| Persistence | SharedKernel |
| Platform | SharedKernel, Persistence |
| Identity | SharedKernel, Persistence |
| Media | SharedKernel, Persistence |
| Content | SharedKernel, Persistence, Media (contracts only: `IMediaService`) |
| Forms | SharedKernel, Persistence |
| Bakery | SharedKernel, Persistence, Content (block + SEO contracts), Media, Forms |
| CookingTeacher | SharedKernel, Persistence, Content, Media, Forms |
| Shop | SharedKernel, Persistence, Content, Media, Forms (outbox, form token) |
| Studio | SharedKernel, Persistence, Content, Media, Forms (outbox, form token) |
| Web.Public | all modules |
| Web.Cms | all modules |

Platform (provisioning) needs to seed pages/menus: it depends on an `IVerticalTemplate` **interface in SharedKernel**, implemented by Content/Bakery/CookingTeacher and discovered via DI — so Platform does not reference them. Enforced by `Orak.ArchitectureTests`. Provisioning reaches Identity (`ITenantOwnerCreator`) and the default rows of modules (`ITenantDefaults`) in the same way.

What a vertical enables (modules, themes, public routes, CMS sections) is looked up through `IVerticalCatalog`, an interface in SharedKernel implemented by Platform. Blocks are not listed there: a block names its required module, and the catalogue says whether that module is enabled. A vertical can have more than one module (`FabricShop` has `Shop` and `Fabric`, `ClothingShop` has `Shop` and `Clothing`, [ADR-0024](adr/ADR-0024-shops-with-and-without-fabric.md)); code asks for the module and not for the vertical, with `TenantModules` in a request and `ITenantDirectory.ListAsync(module)` in a background job. A path is refused only when it begins with one of a module the vertical does not have. The hosts apply the answer: public routes with F-PUB-03, the CMS menu and screens with each module's first screen.

Modules write audit entries through `IAuditService`, an interface in SharedKernel implemented by Platform and resolved via DI, so no module references Platform for auditing.

In the same way Identity and the CMS host look a tenant up through `ITenantDirectory`, an interface in SharedKernel implemented by Platform. Background jobs of a module get the tenants of its vertical from it and open a tenant scope for each, so they need no query across tenants.

Plan limits are read through `IPlanLimits`, implemented by Platform: the module that owns a kind of row enforces its limit ([BUSINESS-MODEL.md](../01-product/BUSINESS-MODEL.md) §2).

Services authorize through `IPermissionGuard`, an interface in SharedKernel implemented by Identity, so no module references Identity for authorization ([SECURITY.md](SECURITY.md) §3).

## 4. Request pipelines

**Public (`Orak.Web.Public`)** — ordered middleware:
1. `ForwardedHeaders` (trusted proxy only) → 2. exception handler (generic Persian error page) → 3. security headers (before anything that can answer, so error pages and the unknown-host 404 carry them too) → 4. rate limiter → 5. response compression (Brotli/gzip) → 6. `TenantResolutionMiddleware` ([ADR-0003](adr/ADR-0003-host-based-tenant-resolution.md); `/health` and the files shipped with the app need no tenant) → 7. `CanonicalAddressMiddleware` (301 to the primary domain, without a slash at the end or Latin capitals; not for `/.well-known/acme-challenge`), `Redirect` table lookup → 8. OutputCache (§5; only pages that ask for it) → 9. routing → Razor Pages / endpoints.
Routes: `/` and `/{*slug}` → `PageRenderer` (published `PageVersion`); fixed module routes (`/products`, `/products/{slug}`, `/branches`, `/cake-request`, `/order-request`, `/courses`, `/courses/{slug}`, `/course-registration`, `/instructor`, and for Shop the routes in [SHOP.md](../04-modules/SHOP.md) §2); `GET /forms/token`, `POST /forms/{type}`; `/media/{id}/{variant}` (WebP, or the format of the upload for a client whose `Accept` does not name WebP; the CMS has the same route for signed-in staff); `/sitemap.xml`, `/robots.txt`, `/manifest.webmanifest`, `/sw.js`, `/offline`; `/__preview/{token}`; `/health`.

**CMS (`Orak.Web.Cms`)** — `ForwardedHeaders` (trusted proxy only) → exception handler → login rate limiter → cookie auth → password change gate → authorization policies → tenant context from claim → antiforgery → Blazor endpoints. Account endpoints (login/logout) are static SSR.

## 5. Public rendering model

- `PageRenderer` loads the published `PageVersion`, deserializes `BlocksJson` into typed block models via the registry, runs each block's **loader** (resolving referenced products/courses/media in batched, tenant-filtered queries), then renders each block with a **ViewComponent** inside the theme layout.
- Theme = layout + CSS tokens + optional partial overrides under `wwwroot/themes/{themeId}/`. See [DESIGN-SYSTEM.md](../03-design/DESIGN-SYSTEM.md), [BLOCK-SYSTEM.md](../03-design/BLOCK-SYSTEM.md).
- Caching: full-page output cache per host/path, invalidated by tag on publish, entity change, settings/theme change. Because these changes happen in the **CMS** process and the cache lives in the **Public** process, invalidation goes through the `CacheInvalidations` table polled by Public every 2 s ([ADR-0014](adr/ADR-0014-cross-app-cache-invalidation.md)); changes are public within ~2 s. TTL 10 minutes as a safety net. `POST` and preview are never cached.
  - As built (F-PUB-04): a page is kept only if it asks for it with `[OutputCache(PolicyName = …)]` (`PageCachePolicy`), and only for an `Active` tenant and a 200 without `Set-Cookie`. The key holds scheme, host, path, tenant id, the **version** of the tenant, the known part of the query in one spelling and the number of lines in the visitor's cart. The rest of the query is ignored, so a kept page may show nothing of it.
  - A page that says something else from a moment on calls `PageCachePolicy.KeepUntil`, as the layout does for the end of an announcement (F-CNT-15).
  - The version (`PageCache`) goes up with each change of the tenant. A page that was being made during the change is so kept under the old version, where nobody finds it.
  - `CacheInvalidationPoller` reads the rows of the last 2 minutes again each time and skips those it knows, because a row gets its id before its transaction is committed: a lower id can appear after a higher one. After a start it begins at the youngest row older than 2 minutes.
  - Without a successful reading for 15 seconds, or with `Features:PageCache` = `false`, every page is made anew. A change in the public app itself (an order takes stock) forgets the pages of the tenant at once.
  - What a page shows of its visitor is added by a script afterwards: the hearts of the favourites and their number ([ADR-0030](adr/ADR-0030-favourites-of-visitors.md)).
  - Kept pages are sent `Cache-Control: private, no-cache` with an `ETag`: browsers and proxies ask each time and get a 304 when nothing changed.
  - **A service that changes something visible on the site calls `ICacheInvalidationPublisher.Publish` before its `SaveChanges`**, `CacheTags.Pages` for content and `CacheTags.Domains` for a domain or the status of a tenant. What concerns all sites (`PlatformSettingsService`) publishes one row in the scope of each active tenant, in one transaction.
- Kept data (F-PUB-07, [ADR-0022](adr/ADR-0022-kept-data-in-memory-or-redis.md)): what the page cache does not answer still needs the profile, the menu, the filters, the discounts to show, the text pages and the address of an image. The readers of these ask `ITenantCache.GetOrReadAsync(name, read)`.
  - The public app keeps them (`TenantCache`), for 10 minutes at most, in memory or also in Redis (`Cache:Redis`). The CMS reads each time (`NoTenantCache`).
  - A value counts as long as the tenant has no change since it was read. It uses the news of the page cache, so the rule about `Publish` above covers it. `Features:DataCache` = `false` switches it off.
  - **Never for a price somebody pays, stock, access, or data of one visitor.** `DiscountReader` has both: `ShownAsync` (kept) for pages, `LiveAsync` (read) for cart, checkout and orders.
  - `null` is not kept, so that made-up addresses do not fill the memory. A reader that wants to keep "there is none" returns an empty list. What ends by the clock is kept with its end and checked at each use.
  - A kept type must survive JSON (`HashSet<T>`, not `IReadOnlySet<T>`) and is shared by requests, so nobody changes it. A new one needs a page in `Redis_IsSharedByServersAndTheSiteLivesWithoutIt`.
- No client framework on public pages. JS is progressive enhancement (gallery lightbox, form submit via fetch with graceful fallback) in one small self-hosted bundle.

## 6. Cross-cutting concerns

| Concern | Decision | Owner doc |
|---|---|---|
| Tenancy | `ITenantContext`, query filters, SaveChanges guard | [MULTITENANCY.md](MULTITENANCY.md) |
| AuthN/AuthZ | Identity + policies | [SECURITY.md](SECURITY.md) |
| Localization | `.resx`, fa-IR, Jalali | [ADR-0007](adr/ADR-0007-persian-rtl-first.md) |
| Config | `appsettings` + env vars + secrets store; options classes validated at startup | [DEPLOYMENT.md](../06-development/DEPLOYMENT.md) |
| Errors | `Result<T>` for expected failures; global handler logs with correlation id | [CODING-STANDARDS.md](../06-development/CODING-STANDARDS.md) |
| Background work | `IHostedService`: outbox email/SMS sender, cache invalidation poller (Public, [ADR-0014](adr/ADR-0014-cross-app-cache-invalidation.md)), domain verification poller, shop payment reconciliation (CMS), subscription status updater | [DEPLOYMENT.md](../06-development/DEPLOYMENT.md) |
| Logging | Serilog enriched with `TenantId`, `CorrelationId`, host; no PII (mobile numbers masked) | [DEPLOYMENT.md](../06-development/DEPLOYMENT.md) |
| Health | `/health/live`, `/health/ready` (DB + storage writable) | [DEPLOYMENT.md](../06-development/DEPLOYMENT.md) |

## 7. Technical decisions not requiring an ADR

- **Migrations:** EF Core migrations in `Orak.Persistence`; a single migration history; applied by a migration bundle during deployment, never on app startup in production.
- **Time:** inject `TimeProvider`; never `DateTime.UtcNow` directly.
- **Ids:** `Guid.CreateVersion7()`.
- **Money:** `decimal(18,0)` for IRR/IRT amounts in platform billing and in the Shop module (whole Rial, shown as Toman, [ADR-0015](adr/ADR-0015-shop-vertical-and-online-payment.md)); Bakery and course prices are free text (A-07).
- **JSON columns:** `nvarchar(max)` + `CHECK (ISJSON(col)=1)`; serialized with `System.Text.Json` source-generated contexts per module.
- **API surface:** no public REST API in MVP. Only the specific HTTP endpoints listed in §4.
