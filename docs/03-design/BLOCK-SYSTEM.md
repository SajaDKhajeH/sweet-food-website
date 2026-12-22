# Block System, Themes in Rendering, and Publishing Workflow

> **Owner of:** block model, MVP block catalogue, validation/rendering contracts, page publishing workflow, preview. Storage rationale: [ADR-0005](../02-architecture/adr/ADR-0005-block-content-as-versioned-json.md). Visual tokens: [DESIGN-SYSTEM.md](DESIGN-SYSTEM.md). Editor UX: [CMS-UX.md](CMS-UX.md).

## 1. Concepts

- **Page** → ordered list of **sections** → each section holds ordered **blocks**. (`BlocksJson` = `{ "schema": 1, "sections": [ { "id", "layout": "full|contained", "background": "none|soft|brand", "blocks": [ Block ] } ] }`.)
- **Block instance:** `{ "id": "<guid>", "type": "Hero", "schemaVersion": 1, "props": { … } }`.
- **Block definition** (code, `IBlockDefinition`): `Type` key, `DisplayNameKey` (resx), `Category`, `RequiredModule` (`Core` | `Bakery` | `CookingTeacher`), `SchemaVersion`, `DefaultProps`, `Validate(props) → Result`, `Sanitize(props)`, `Upgrade(fromVersion, props)`, `Loader` (optional: batched data loading), `References(props) → MediaIds/EntityIds` (feeds `MediaUsage`).
- **Renderer:** one ViewComponent per type in `Orak.Web.Public` (`{Type}BlockViewComponent`), receiving a typed model. **Editor:** one Blazor component per type in `Orak.Web.Cms` (property form generated from a small field descriptor list: text, textarea, richtext, number, select, toggle, media-picker, entity-picker, link-picker, repeater).
- Availability: a block type is offered/rendered only if `RequiredModule` is enabled for the tenant's `Vertical` ([ADR-0006](../02-architecture/adr/ADR-0006-one-vertical-per-tenant.md)). Rendering a block of a disabled module (e.g. after data fix) renders nothing and logs a warning.

## 2. MVP block catalogue

### Core (all tenants)
| Type | Props (summary) |
|---|---|
| `Hero` | headline, subheadline, backgroundMediaId?, ctaLabel?, ctaLink?, alignment, height (`sm|md|lg`) |
| `RichText` | html (sanitized), width (`narrow|normal`) |
| `ImageText` | mediaId, imageSide (`start|end`), title, html, ctaLabel?, ctaLink? |
| `ImageGallery` | mediaIds[] (max 24), columns (2–4), lightbox (bool) |
| `FeatureList` | items[]: {iconKey, title, text}, columns |
| `CallToAction` | title, text?, buttonLabel, link, style |
| `Faq` | items[]: {question, answerHtml} (+ emits FAQPage JSON-LD) |
| `Testimonials` | items[]: {quote, author, role?, avatarMediaId?} (tenant-entered text; **no** ratings in MVP) |
| `ContactInfo` | showPhone, showMobile, showEmail, showAddress, showSocial (data from `SiteSettings`) |
| `ContactForm` | title?, intro?, successMessageOverride? (submits `SubmissionType.Contact`) |
| `MapLink` | label, address override?, lat/lng override? → "open in Neshan/Balad/map app" links (Q-12) |
| `Spacer`/`Divider` | size / style |

### Bakery (`RequiredModule = Bakery`)
`ProductGrid` (categoryId?, featuredOnly, limit 4–24, columns) · `ProductCategoryList` · `FeaturedProducts` (alias of ProductGrid featuredOnly; kept as a preset, not a separate type) · `BranchList` · `OpeningHours` (branchId? default main) · `CakeRequestForm` · `OrderRequestForm`.

### Cooking Teacher (`RequiredModule = CookingTeacher`)
`InstructorBio` (compact/full) · `SpecialtyList` · `ExperienceTimeline` · `CourseGrid` (categoryId?, featuredOnly, limit) · `CourseCategoryList` · `CourseRegistrationForm` (courseId? fixed or visitor-selectable).

Adding a block = implement definition + renderer + editor component + unit tests + catalogue row here (see [FEATURES.md](../07-project-management/FEATURES.md) F-CNT-04…).

## 3. Validation rules (all blocks)

- Max 60 blocks/page; max 200 KB `BlocksJson`; props strictly typed; unknown props dropped on save; strings length-limited; links must be internal path (`/…`), `tel:`, `mailto:` or `https://` URL; media/entity ids must exist **in the same tenant** (checked on save; missing → validation error; on later deletion → render fallback + CMS warning "broken reference").
- Rich text → `HtmlSanitizer` allow-list ([SECURITY.md](../02-architecture/SECURITY.md) §4).
- Publish revalidates everything and rejects if any block fails.

## 4. Page types and routing

- `Home` — route `/`, exactly one, not deletable, slug empty.
- `Standard` — route `/{slug}` (single segment in MVP; no nested paths). Reserved slugs (cannot be used): `products`, `product-categories`, `branches`, `courses`, `course-categories`, `instructor`, `cake-request`, `order-request`, `course-registration`, `shop`, `p`, `cart`, `checkout`, `order`, `forms`, `media`, `account`, `cms`, `platform`, `admin`, `api`, `health`, `sitemap.xml`, `robots.txt`, `manifest.webmanifest`, `sw.js`, `offline`, `theme.css`, `__preview`, `static`, `assets`.
- Module routes (rendered by module Razor Pages in theme layout, not block-based): `/products`, `/products/{slug}`, `/branches`, `/courses`, `/courses/{slug}`, `/instructor`. A tenant may *also* build a custom "Menu" or "About" page using blocks. Module routes are enabled according to `Vertical`.
- Starter pages seeded by `IVerticalTemplate`: Bakery → Home, About, Contact (+ module routes); Cooking Teacher → Home, About (instructor-focused), Contact.
- Contact page uses the `ContactInfo` + `ContactForm` + `MapLink` blocks, editable like any page.

## 5. Publishing workflow

```mermaid
stateDiagram-v2
  [*] --> Draft: create page
  Draft --> Draft: edit (autosave, A-14)
  Draft --> Published: Publish (validate OK)
  Published --> Published: edit → new Draft version exists (HasUnpublishedChanges)
  Published --> Published: Publish draft (old → Superseded)
  Published --> Unpublished: Unpublish
  Unpublished --> Published: Publish
  Unpublished --> [*]: Delete (never for Home)
```

Rules (names per [DOMAIN-MODEL.md](../02-architecture/DOMAIN-MODEL.md)):
1. Editing a `Published` page creates a `Draft` `PageVersion` cloned from the published one (if none exists); the public site keeps serving the Published version.
2. **Publish:** requires role `TenantOwner`/`TenantEditor`, subscription allows publishing (A-16), full validation passes; in one transaction: draft → `Published` (`PublishedAt/By`), previous published → `Superseded`, `Page.PublishedVersionId` updated, `Page.Status = Published`, `MediaUsage` refreshed, `AuditLog` written, `CacheInvalidation` rows for `page:{id}` and `sitemap` added; the Public app evicts them within ~2 s ([ADR-0014](../02-architecture/adr/ADR-0014-cross-app-cache-invalidation.md)).
3. **Discard draft:** deletes the Draft version (Published untouched).
4. **Rollback:** pick any `Superseded` version → creates a new `Draft` with its content (not an instant publish); user reviews and publishes.
5. **Unpublish:** `Page.Status = Unpublished`; public returns 404 (410 if `Redirect` absent after 30 days is *not* implemented); page excluded from sitemap and menus (menu items to unpublished pages are hidden at render and flagged in CMS).
6. **Concurrency:** `RowVersion` on draft; a second editor saving stale draft gets a conflict dialog (reload / overwrite). Single-user soft lock banner "X is editing" (best effort, via last-activity stamp) is optional.
7. **Slug change on published page:** requires confirmation; creates a `Redirect` from old path.
8. **Retention:** latest 20 non-draft versions kept.
9. Scheduling is out of MVP.

## 6. Preview

- CMS "Preview" opens an iframe/new tab to `https://{tenant primary host}/__preview/{token}` where `token` is a Data-Protection-signed payload (`tenantId`, `pageVersionId`, expiry 10 min, single page). Public app validates, renders that version (Draft or any), sets `X-Robots-Tag: noindex`, `Cache-Control: no-store`, skips output cache, shows a "Preview" ribbon. Device-width toggles (mobile/tablet/desktop) are CSS-only in CMS around the iframe.
- Module preview (product/course) uses the same mechanism with `entityId`.
- Preview tokens never grant access to other versions/tenants; the host must match the token's tenant.

## 7. Rendering performance rules

- Loaders batch per type (one query per entity type per page), `AsNoTracking`, projection to render models.
- Images: `<img>` with `srcset` from `MediaVariant`s, `width/height`, `loading="lazy"` (except first Hero → `fetchpriority="high"`), `decoding="async"`.
- Page HTML ≤ ~100 KB typical; no render-blocking third-party; theme CSS ≤ ~60 KB gzip.

## 8. Extensibility rule

New blocks, themes and verticals are added **in code via PRs**; tenants never upload code. Avoid generic "custom block"/scripting features.
