# Features and Acceptance Criteria

> **Owner of:** feature IDs, scope per feature, dependencies, and acceptance criteria (AC). [ROADMAP.md](ROADMAP.md) references IDs only and never restates AC. Each feature is a small, independently testable PR-sized slice. Done = AC met + [DEFINITION-OF-DONE.md](../06-development/DEFINITION-OF-DONE.md).
>
> **Priority:** `MVP` in scope for the launch · `R1.1` committed for the release right after launch (Cooking Teacher vertical, see ROADMAP) · `BLOCKED(Q-xx)` waiting on an open question · `POST` post-MVP (listed for traceability only).
> `PILOT` needed for the shop pilot, before the Bakery launch. Features of other groups that the pilot also needs, some of them as a smaller first slice, are listed in [ROADMAP](ROADMAP.md#shop-pilot-one-month-plan).
> **Dep:** feature IDs that must be done first. Terms follow [DOMAIN-MODEL.md](../02-architecture/DOMAIN-MODEL.md).
> AC conventions: "isolation suite green" means [MULTITENANCY.md](../02-architecture/MULTITENANCY.md) §7 passes with the new entities included automatically.

---

## F-FND — Foundation

| ID | Feature | Pri | Dep | Acceptance criteria |
|---|---|---|---|---|
| F-FND-01 | Solution skeleton & CI | MVP | – | `OrakWebPlatform.sln` with projects/layout per ARCHITECTURE §3; `Directory.Build.props`, central packages, `.editorconfig`; CI runs build + format check + empty test projects; both web apps start and respond on `/health/live`. |
| F-FND-02 | SharedKernel essentials | MVP | 01 | `ITenantOwned`, `IPlatformOwned`, `ITenantContext(+Accessor)`, `Result<T>/Error`, `TimeProvider` usage, helpers: slug normalizer, `09xxxxxxxxx` mobile normalizer/validator, Persian/Arabic digit + `ي/ك` normalizer; unit tests cover Persian edge cases (ZWNJ preserved, `+98`/`0098` formats, invalid numbers). |
| F-FND-03 | `OrakDbContext` + SQL Server + first migration | MVP | 01,02 | Context with assembly-scan config; module schemas created; collation verified & documented (DATABASE §1); migration applies to empty DB in Testcontainers; `READ_COMMITTED_SNAPSHOT` on; Data Protection keys persisted to DB. |
| F-FND-04 | Tenancy infrastructure | MVP | 03 | Convention query filter, SaveChanges interceptor (stamp/verify), fail-closed when unresolved, `TenantIsolationException`, `BeginScope`. A sample test entity proves read/write isolation. |
| F-FND-05 | Tenant isolation test suite & architecture tests | MVP | 04 | Reflection-driven isolation suite + module dependency matrix + `IgnoreQueryFilters` allow-list + `DateTime.UtcNow`/`Html.Raw` bans, all in CI and failing on violation (proved by a deliberate-violation test fixture). |
| F-FND-06 | Blazor circuit stability spike (ADR-0011 risk) | MVP | 01 | Minimal authenticated Blazor page tested from ≥ 2 Iranian ISPs/mobile networks (manual, documented in ADR-0011 addendum): reconnect behaviour, latency; decision recorded: keep InteractiveServer or open new ADR. |
| F-FND-07 | Localization, RTL, Jalali infrastructure | MVP | 02 | `IStringLocalizer` setup with `fa` resx; `IDateFormatter` (Jalali, Asia/Tehran), `FaDigits`; Vazirmatn self-hosted; `<html lang=fa dir=rtl>` layouts in both apps; Jalali conversion tests (leap years, boundaries); resx completeness test. |
| F-FND-08 | Logging, correlation, health checks, error pages | MVP | 01 | Serilog JSON with `TenantId`/`CorrelationId`; mobile masking; `/health/live`,`/health/ready`; global exception handler returns Persian generic page with correlation id; no stack traces in prod. Persian pages of IIS while a release is uploaded or the app cannot start (DEPLOYMENT §12). |
| F-FND-09 | Options validation & config scaffolding | MVP | 01 | Options classes for settings listed in DEPLOYMENT §3 validated at startup; invalid config fails startup with clear message; dev defaults for `orak.localhost`. |
| F-FND-10 | SMS sender abstraction | MVP | 01 | `ISmsSender` contract, fake sender (logs, captured in tests), one Iranian-provider adapter behind config (`Sms:*`); adapter has a contract test against the provider sandbox when credentials exist; the provider is Kavenegar (ADR-0017). Persian text encoding (Unicode) verified. |

## F-IDN — Identity and Authorization

| ID | Feature | Pri | Dep | Acceptance criteria |
|---|---|---|---|---|
| F-IDN-01 | Identity setup, roles, seeding CLI | MVP | FND-03 | `ApplicationUser` (mobile username, `TenantId?`), roles `SuperAdmin`,`TenantOwner`,`TenantEditor` seeded; CLI command creates first SuperAdmin; password policy per SECURITY §2 incl. deny-list; unique mobile globally. |
| F-IDN-02 | Login/logout (CMS) | MVP | 01, FND-07, PLT-01 | Static-SSR login page; `__Host-` cookie flags verified; wrong credentials give generic Persian error; successful login redirects by role; logout clears cookie; audit entries for login success/failure. |
| F-IDN-03 | Lockout & login rate limit | MVP | 02 | 5 failures → 15-min lockout; IP limit 10/min returns 429; tests for both. |
| F-IDN-04 | Forced password change | MVP | 02 | Users flagged `MustChangePassword` can only reach the change page until done; new password must meet policy and differ from temporary one. |
| F-IDN-05 | Tenant context from claims + security stamp checks | MVP | 02, FND-04 | CMS sets `ITenantContext` from `tenant_id` claim at request and per Blazor circuit; deactivating user/suspending tenant invalidates session within 5 min (test with fake clock); SuperAdmin has no tenant context by default. |
| F-IDN-06 | Authorization policies & matrix tests | MVP | 05 | Policies `RequireSuperAdmin/RequireTenantOwner/RequireTenantStaff`; permissions table in code equals SECURITY §3; data-driven matrix test green. |
| F-IDN-07 | Tenant user management (owner) | MVP | 06, FND-07 | Owner lists/creates/deactivates editors and resets their password (temporary, shown once); cannot remove/demote the last active `TenantOwner`; plan `maxUsers` enforced; all actions audited; editor cannot access (403/hidden). |
| F-IDN-08 | Account page | MVP | 02 | User changes own display name and password (current password required); changes audited. |
| F-IDN-09 | Self-service password reset via SMS OTP | MVP | 02, FND-10 | Flow per CMS-UX §3.1a and SECURITY §2: 6-digit code, 2-min validity, 5 attempts, 3 sends/mobile/15 min and 10/hour/IP; same response for unknown mobiles and for a SuperAdmin, who gets no code (product owner, 2026-12-23) but `reset-superadmin-password` on the server; success updates security stamp (other sessions end) and is audited; OTP never logged; tests with fake clock and fake SMS sender. |

## F-PLT — Platform and Super Admin

| ID | Feature | Pri | Dep | Acceptance criteria |
|---|---|---|---|---|
| F-PLT-01 | Tenant, Plan, Subscription entities & `AuditLog` | MVP | FND-03 | Tables per DATABASE; `AuditLog` append-only via `IAuditService`; reserved-slug list enforced; unit tests of slug rules and status transitions. |
| F-PLT-02 | Super Admin shell | MVP | IDN-06, FND-07 | `/platform` area restricted to `SuperAdmin` (optional IP allow-list config); distinct top bar; non-SuperAdmin gets 404; navigation entries stubbed. |
| F-PLT-03 | Tenant provisioning service | MVP | PLT-01, FND-04, IDN-01 | `ProvisionAsync` is atomic and idempotent per MULTITENANCY §8 (tenant, platform subdomain, owner + temp password, defaults, subscription, audit); failing step rolls back everything; duplicate/reserved slug rejected; works for both verticals (starter content hook via `IVerticalTemplate`, templates themselves in BAK-09/CKT-09). |
| F-PLT-04 | Tenant management UI | MVP | 02, 03 | List with filters (vertical, status, plan), create form per CMS-UX §3.1 showing one-time password, detail page, edit name; activate; pagination/search. |
| F-PLT-05 | Suspend / reactivate / archive tenant | MVP | 04, DOM-01 | Suspended: public 503 page, CMS login blocked, existing sessions end ≤ 5 min; archived: public resolves nowhere; all actions require reason and are audited; reactivate restores. |
| F-PLT-06 | Support access | POST | 04, IDN-05 | SuperAdmin can enter a tenant CMS in a bannered session via `BeginScope`; entry/exit and every write recorded in `AuditLog`; exit restores platform context; no user impersonation; test proves isolation holds to the chosen tenant only. |
| F-PLT-07 | Audit log viewers | MVP | 01 | Platform viewer (filter by tenant/actor/action/date) for SuperAdmin; paged. (For owners: F-PLT-10.) |
| F-PLT-08 | Vertical catalog & template contract | MVP | FND-02 | `IVerticalCatalog` maps `Vertical` → enabled modules/blocks/themes/routes; `IVerticalTemplate` contract in SharedKernel; test that disabled module routes/blocks/nav are unavailable to the other vertical. |
| F-PLT-09 | Tenant CLI | PILOT | 03 | `create-tenant` (name, slug, vertical, owner name and mobile) prints the one-time password; `set-domain` makes a custom domain `Active` and primary, separately because the domain is often chosen later; `activate-tenant` ends `PendingSetup`; `reset-owner-password`, and `reset-superadmin-password` for a SuperAdmin, set a temporary password and change the security stamp; all call the services, are audited, and refuse invalid input with a clear message. Covers the pilot until F-PLT-04 and F-IDN-09. |
| F-PLT-10 | Activity log of a site | PILOT | 07 | CF-17. The owner sees who changed what in the own site, by person and period; nothing of another tenant (test), nothing that the system did by itself, no decisions of the platform; people of the platform appear as support. |
| F-PLT-11 | New password for an owner | PILOT | 04, 09 | CP-01. From the page of the tenant, after a question; shown once; ends the sessions; only for an owner of that tenant, never for a SuperAdmin or editor (test). |
| F-PLT-12 | Primary domain | PILOT | 04, DOM-01 | CP-02. Sets or changes the primary domain, or goes back to the address of the platform; a taken or reserved host is refused; the page says what has to be ready on the server first; audited. |
| F-PLT-13 | Health of the shops | PILOT | 04, SHP-23, SHP-24 | CP-03. Per shop: failed and late messages, unclear payments, last order; and when the background jobs ran last. Counts only, no name, number or amount of a buyer; SuperAdmin only (test). |
| F-PLT-14 | Last line of every site | PILOT | 02, PUB-01, PUB-04 | The SuperAdmin sets one text (required, up to 80 characters) and one optional https address for the footer of all sites at `/platform/settings`; every active site shows it within seconds, as a link when it has an address; anyone else is refused (test); no script or other scheme (test); audited; without a row the site says the default text. |

## F-MED — Media

| ID | Feature | Pri | Dep | Acceptance criteria |
|---|---|---|---|---|
| F-MED-01 | `IFileStorage` + local disk implementation | MVP | FND-04 | Save/open/delete/exists under `{root}/{TenantId}/…`; server-generated paths; traversal attempts rejected; tenant taken from context; unit + integration tests; backup path documented. |
| F-MED-02 | Upload pipeline & variants | MVP | 01 | JPEG/PNG/WebP ≤ 10 MB accepted; magic-byte + decode validation; dimension cap; EXIF stripped; variants `thumb/md/lg/original` (+WebP) created; oversized, wrong-type and disguised fixtures rejected with Persian errors; what a polyglot appends to a real image is not stored; image library license verified & recorded in ADR-0016. |
| F-MED-03 | Media library UI | MVP | 02, IDN-06 | Grid/list, multi-upload with progress/errors, search, alt-text edit, soft delete; mobile usable at 360 px. |
| F-MED-04 | Media picker component | MVP | 03 | Reusable single/multi picker dialog returning asset ids; used by settings/logo (CNT-01) first; component tests. |
| F-MED-05 | Public media endpoint | MVP | 02, PUB-01 | `/media/{id}/{variant}` serves only assets of the resolved tenant (other tenant id → 404); immutable cache headers, `ETag`; `Processing`/deleted → 404; no directory listing. |
| F-MED-06 | Usage tracking & delete rules | MVP | 03 | `MediaUsage` maintained for SiteSettings, products, courses, page versions (on save/publish); deleting a referenced asset blocked with usage list; unreferenced → soft-deleted; cleanup worker purges after 30 days. |
| F-MED-07 | Storage quota | MVP | SUB-01 | Upload refused when `maxMediaStorageMb` exceeded with clear message; usage bar shown; counted by variants too; existing files never deleted. |

## F-CNT — Content (site settings, blocks, pages, themes)

| ID | Feature | Pri | Dep | Acceptance criteria |
|---|---|---|---|---|
| F-CNT-01 | Site settings | MVP | IDN-06, MED-04 | Owner edits business name, tagline, logo, favicon, contact data, social links (validated URLs/handles), default SEO, notification email; defaults seeded at provisioning; editor cannot edit (403); changes audited and invalidate public cache. |
| F-CNT-02 | Block engine core | MVP | FND-02 | `IBlockDefinition` registry, `BlocksJson` schema (sections/blocks), validation, sanitization hook, upgrader pipeline, reference extraction; limits (60 blocks, 200 KB); unknown types/props rejected; vertical gating via catalog; unit tests incl. schema-version upgrade. |
| F-CNT-03 | Pages & page list | MVP | 02, PLT-08 | `Page`/`PageVersion` entities; create/rename/delete(draft-never-published only)/slug rules (unique, reserved, Unicode); exactly one Home (non-deletable); list with status chips; plan `maxPages` enforced; isolation suite green. |
| F-CNT-04 | Core blocks A | MVP | 02 | `Hero`, `RichText`, `ImageText`, `CallToAction`, `Spacer/Divider`: definitions + renderers + editor forms; AC per BLOCK-SYSTEM §3; render in all MVP themes; snapshot tests. |
| F-CNT-05 | Core blocks B | MVP | 04 | `ImageGallery` (lightbox progressive), `FeatureList`, `Faq` (+FAQPage JSON-LD), `Testimonials`, `ContactInfo`, `MapLink` with Neshan/Balad/geo deep links; same AC style. |
| F-CNT-06 | Rich text editor & sanitizer | MVP | FND-07 | Tiptap-based `RichTextEditor` (RTL, toolbar per CMS-UX §5) or documented fallback; server-side sanitizer with XSS corpus tests (scripts, `javascript:` links, event handlers, iframes, CSS) all neutralized; output allow-list per SECURITY §4. |
| F-CNT-07 | Page editor UI | MVP | 03, 04, 06, MED-04 | Block outline add/reorder (drag + buttons)/duplicate/delete(undo)/hide; property forms per block; validation errors inline; autosave ~15 s with state indicator; unsaved-changes guard; usable at 360 px; component tests for reorder/add/remove. |
| F-CNT-08 | Draft/publish/unpublish/rollback | MVP | 07, PUB-02 | Behaviour exactly per BLOCK-SYSTEM §5: published stays live while draft edited; publish validates & is transactional; supersede, rollback-as-draft (a simple "restore previous published version" action; full history UI is F-CNT-13, post-MVP), unpublish → 404; retention 20; roles per matrix; audit; cache invalidated; state-machine tests incl. concurrency conflict. |
| F-CNT-09 | Preview | MVP | 08 | Signed 10-min preview token; Public renders any version `noindex`, `no-store`, ribbon; token for tenant A fails on tenant B host; device-width toggles in CMS. |
| F-CNT-10 | Menus | MVP | 03 | Header/footer menus: items to page / module route / URL, one nesting level, reorder; unpublished page hidden at render and flagged in CMS; seeded at provisioning; editor allowed. |
| F-CNT-11 | Slug-change redirects | MVP | 03, PUB-02 | Slug change on a published page asks for confirmation and creates a `Redirect` from the old path (unique `FromPath`; an existing chain is collapsed so no loops/chains arise); public applies 301 before routing; tests for loop/chain prevention. Manual redirect management UI is F-CNT-16 (post-MVP). |
| F-CNT-12 | Theme catalogue, tokens & appearance UI | MVP | 01, PUB-01 | 2 code-defined themes for the launch (`orak-base`, `orak-bakery`; `orak-chef` ships with F-CKT-09); token whitelist/validation incl. contrast check; `/theme.css?v=` per tenant; switch theme with confirmation; reset to defaults; bundled font licenses verified; owner-only; cache invalidated. |
| F-CNT-14 | Contact button | MVP | 01, PUB-01 | Replaces the contact bar of a phone (product owner, 2026-12-23). On every public page a round button at the bottom right. With one way to reach the business (mobile, phone, WhatsApp, Telegram, Eitaa, Rubika, Instagram, email) it shows the logo of that way and leads there; with more it opens one named circle for each; with none it is not there (test). Calm waves around it; on a phone it leaves while scrolling down and comes back while scrolling up; no movement for visitors who asked their device for less of it. Never over the button of a purchase or the install hint; no foreign request; usable with the keyboard. Aparat is left out, because nobody is reached there. |
| F-CNT-15 | Announcement bar | MVP | 01, PUB-01 | Owner sets plain text (≤ 200), optional link (a path of the site or `https`) and optional last day (Jalali, stored UTC); shown above the header on every public page until the end date (evaluated at render; cached pages expire by the end date or via tag invalidation); empty text = no bar; text encoded, no HTML; editor allowed; audited. |
| F-CNT-16 | Manual redirect management UI | POST | 11 | Owner lists, adds, edits and deletes redirects (unique `FromPath`, no loops/chains) with loop detection tests. Deferred from MVP on 2026-12-14. |
| F-CNT-17 | CMS usability | PILOT | IDN-06, SHP-09 | The findings of [CMS-UX-REVIEW](CMS-UX-REVIEW.md) (UX-01…UX-52) are fixed or say what is left; nothing typed is lost without a question; all errors of a form at once, with the focus on the first; every state readable without colour; text contrast at least 4.5 (test); no page wider than 360 px; a missing page says so with status 404. |
| F-CNT-18 | Icons of the social networks | PILOT | 01, 14, MED-06 | Asked for by the product owner on 2026-12-23. The footer shows the logo of every network with a link instead of its name; the name stays for screen readers and as a tooltip; targets of 44 px. In the site settings the owner can put an image of the media library in place of each logo and go back to the logo; the same icon is in the footer and the contact button (test); an image of another tenant is refused (test); an image in use as an icon cannot be deleted (test). |
| F-CNT-19 | Signs of waiting | PILOT | 17, SHP-16 | Asked for by the product owner on 2026-12-23, for the CMS and the public site. A pressed button with work behind it is disabled and shows a ring until the work is done (test); a second press does nothing; only the pressed button has the ring (test). The next page or new content shows a bar over the page. Saving in the CMS, and sending an order or going to the payment on the site, cover the page with a sentence. The value of the pressed button is still sent; coming back with the browser finds no button blocked. Without JavaScript the site works as before. |
| F-CNT-13 | Page version history UI | POST | 08 | Drawer lists versions (number, state, date, user); restore-as-draft; read-only view of any version. |

## F-PUB — Public Site Runtime

| ID | Feature | Pri | Dep | Acceptance criteria |
|---|---|---|---|---|
| F-PUB-01 | Public app shell & theme layout | MVP | FND-07, DOM-01 | Tenant middleware ordering per ARCHITECTURE §4; theme layout with header/footer from menus & settings; unknown host → generic 404; no foreign requests; security headers + CSP per SECURITY §5 verified by test. |
| F-PUB-02 | `PageRenderer` | MVP | CNT-02, PUB-01 | `/` and `/{slug}` render published version only; Draft/Unpublished/missing → 404; block loaders batch queries (query-count test ≤ N per page); broken references render safely. |
| F-PUB-03 | Module route plumbing | MVP | PUB-01, PLT-08 | Routes `/products…`, `/courses…`, etc. registered only for the tenant's vertical (others 404); shared layout/SEO model. |
| F-PUB-04 | Output caching & invalidation | MVP | PUB-02 | Cache key host+path+allowed query; tag `tenant:{id}`; publish/entity/settings/theme changes evict; tenant B unaffected; preview/POST never cached; cross-app invalidation per ADR-0014 (`CacheInvalidations` table + `CacheInvalidationPoller`, change visible on Public ≤ 5 s in an integration test; poller restart does not replay old rows; cleanup of rows > 24 h). |
| F-PUB-05 | Error pages & status pages | MVP | PUB-01 | Themed 404/500; 503 suspended page; `PendingSetup` shows "coming soon"; `noindex` on all of them. |
| F-PUB-06 | Rate limiting & hardening | MVP | PUB-01 | Limits per SECURITY §6; `ForwardedHeaders` trusted-proxy only (test spoof header ignored); compression enabled. |

## F-FRM — Forms and Requests

| ID | Feature | Pri | Dep | Acceptance criteria |
|---|---|---|---|---|
| F-FRM-01 | Submission model, schemas, reference codes | MVP | FND-04 | `FormSubmission`, `SubmissionNote`, `FormSettings`, `OutboxMessage`; `ISubmissionSchema` contract; reference code unique per tenant, no ambiguous characters; transitions enforced in entity (illegal ones return error); isolation suite green. |
| F-FRM-02 | Public submission endpoint | MVP | 01, PUB-01 | `GET /forms/token`, `POST /forms/{type}`: Origin check, signed token with ≥ 3 s fill time, honeypot, per-IP/tenant rate limits, schema validation, normalization, disabled form → 404; response JSON or redirect; IP stored as salted hash; tests for each rejection path. |
| F-FRM-03 | Contact form block & page JS | MVP | 02, CNT-05 | `ContactForm` block works with JS (fetch, inline errors, success text) and shows clear note without JS; accessible errors; creates `Contact` submission. |
| F-FRM-04 | Requests inbox UI | MVP | 01, IDN-06 | List/filter/search/paging per CMS-UX §3.6; unread badge in nav; detail view renders payload by type; mobile usable; `tel:` links. |
| F-FRM-05 | Status workflow & notes | MVP | 04 | Actions per transitions; notes timeline; reopen terminal states owner-only; delete owner-only; every change audited. |
| F-FRM-06 | Email notification outbox | MVP | 01 | Submission + `OutboxMessage` in one transaction; worker sends via `IEmailSender` with retry/back-off (max 8); failed items visible in CMS; PII minimal in email body (reference + link to CMS); disabled when `NotifyByEmail` false or no email; SMTP provider TBD (Q-21) so tests use fake sender. |
| F-FRM-07 | Form settings UI | MVP | 01 | Owner toggles enable/disable per type, SMS/email notification per type and the notification mobile, edits success message and `MinLeadDays`; changes reflected on public (cache invalidated). |
| F-FRM-08 | Spam handling & retention hooks | MVP | 05 | `Spam` status hides from default list, counts excluded from badge; bulk mark spam/delete (owner); retention worker present but disabled until Q-15. |
| F-FRM-09 | SMS notification to owner | MVP | 06, FND-10 | New submission queues an `OutboxMessage(Channel=Sms)` to `SiteSettings.NotificationMobile` when `NotifyBySms`; body = type + `ReferenceCode` + CMS link, **no visitor name/mobile**; counts against `maxSmsPerMonth`, falls back to email/inbox with an owner warning when exceeded; retries like email; tests with fake sender. |

## F-BAK — Bakery Module

| ID | Feature | Pri | Dep | Acceptance criteria |
|---|---|---|---|---|
| F-BAK-01 | Product categories | MVP | PLT-08, MED-04 | CRUD, sort order, status, image; slug rules; cannot delete with products; hidden publicly when not `Published`; CMS menu only for Bakery tenants (Cooking tenant gets 404 on routes). |
| F-BAK-02 | Products | MVP | 01 | CRUD with fields per DOMAIN-MODEL, rich description sanitized, status, featured, customizable flag, SEO fields; `maxProducts` enforced; list filters; isolation suite green. |
| F-BAK-03 | Product gallery | MVP | 02, MED-06 | Up to 12 images, reorder, cover rule, alt text; same-tenant `Ready` media only; usage tracked. |
| F-BAK-04 | Branches & opening hours | MVP | PLT-08 | CRUD, main-branch rule, 7-day hours editor with validation (open < close, closed days), `maxBranches` enforced. |
| F-BAK-05 | Public catalog pages | MVP | 02, 03, PUB-03 | `/products`, `/products/{slug}`, `/branches` per BAKERY §2; 404 for unpublished/archived; pagination; open-now enhancement cache-friendly; breadcrumbs; query-count test. |
| F-BAK-06 | Bakery blocks | MVP | 05, CNT-05 | `ProductGrid`, `ProductCategoryList`, `BranchList`, `OpeningHours` with editor forms and renderers; unavailable to Cooking tenants. |
| F-BAK-07 | Cake request form | MVP | FRM-02, 04 | `CakeRequestSchema` per BAKERY §5.1; lead-time rule; `/cake-request` page + `CakeRequestForm` block; creates `CakeRequest` submission with reference code; owner sees full details. |
| F-BAK-08 | Order request form | MVP | FRM-02, 02 | `OrderRequestSchema` per §5.2; product prefill via `?product=`; line limits; creates `OrderRequest`; no pricing logic anywhere (test asserts no price parsing). |
| F-BAK-09 | Bakery starter template | MVP | PLT-03, 06, CNT-10 | Provisioning a Bakery tenant yields pages/menus/settings/draft categories per BAKERY §7; a freshly provisioned tenant publishes and renders without errors. |
| F-BAK-11 | Product availability & dietary badges | MVP | 02, 05 | `Product.IsAvailable` toggle (default true) and `DietaryTags` multi-select (`DietaryTag` enum) in the product editor; unavailable products stay listed with a "فعلاً موجود نیست" badge and no order button, and the order form rejects them (`productId` of an unavailable product → validation error); dietary badges with self-hosted icons and text labels on cards and detail page; quick availability toggle in the product list (one click, audited); no quantities or dates (ADR-0008). |
| F-BAK-10 | Bakery structured data | MVP | 05, SEO-04 | `Bakery`/`LocalBusiness` with hours, `Product` without offers, breadcrumbs; validated by tests. |

## F-CKT — Cooking Teacher Module

| ID | Feature | Pri | Dep | Acceptance criteria |
|---|---|---|---|---|
| F-CKT-01 | Instructor profile | R1.1 | PLT-08, MED-04, CNT-06 | Single profile per tenant (created at provisioning), edit form, publish toggle; `/instructor` 404 until published and minimally filled; Bakery tenant cannot access. |
| F-CKT-02 | Specialties & experience | R1.1 | 01 | Sortable lists CRUD; rendered on `/instructor`; limits (≤ 30 specialties, ≤ 30 experience entries). |
| F-CKT-03 | Course categories | R1.1 | PLT-08 | CRUD, slug rules, delete-blocking, status, image. |
| F-CKT-04 | Courses | R1.1 | 03 | CRUD with fields per DOMAIN-MODEL; level/format enums; registration-open flag; status; SEO; `maxCourses` enforced; isolation suite green. |
| F-CKT-05 | Curriculum | R1.1 | 04 | Sections/items CRUD + reorder within limits (30/50); text only; rendered as accordion; cascade delete with course. |
| F-CKT-06 | Public course pages | R1.1 | 01, 04, 05, PUB-03 | `/instructor`, `/courses`, `/courses/{slug}` per COOKING-TEACHER §2; hidden when unpublished; related courses; paging. |
| F-CKT-07 | Cooking blocks | R1.1 | 06, CNT-05 | `InstructorBio`, `SpecialtyList`, `ExperienceTimeline`, `CourseGrid`, `CourseCategoryList`; unavailable to Bakery tenants. |
| F-CKT-08 | Course registration form | R1.1 | FRM-02, 04 | `CourseRegistrationSchema`; only for published & open courses; duplicate guard (same mobile+course within 24 h returns existing reference code); `/course-registration` page + block; submission carries `RelatedEntityId`. |
| F-CKT-09 | Cooking starter template | R1.1 | PLT-03, 07, CNT-10 | Provisioned Cooking tenant gets pages/menus/draft sample content per COOKING-TEACHER §7 and renders without errors after publish; `orak-chef` theme added to the catalogue. |
| F-CKT-10 | Cooking structured data | R1.1 | 06, SEO-04 | `Person`, `Course` (no offers), breadcrumbs; validated by tests. |

## F-SHP — Shop Module

Rules: [SHOP.md](../04-modules/SHOP.md), [ADR-0015](../02-architecture/adr/ADR-0015-shop-vertical-and-online-payment.md).

| ID | Feature | Pri | Dep | Acceptance criteria |
|---|---|---|---|---|
| F-SHP-01 | Shop module, vertical and categories | PILOT | PLT-08, IDN-06 | `Vertical.Shop`, module project, schema and architecture-test row; `ShopSettings` entity; category CRUD with text, image, order, status; slug rules; delete blocked while it has products; other verticals get 404 on every shop route; isolation suite green. |
| F-SHP-02 | Products, colours, stock and images | PILOT | 01, MED-02, CNT-06 | CRUD with the fields of DOMAIN-MODEL §3.8; price typed in Toman, stored in Rial (test); at least one variant; stock adjusted per variant and audited, without overwriting a concurrent sale (test); up to 12 images uploaded inside the editor, one cover; decimal quantities accept Persian digits and `٫`; archive instead of delete once ordered. |
| F-SHP-03 | Public catalogue | PILOT | 02, PUB-03, MED-05 | Home, `/shop`, category and product pages per SHOP §2; unpublished → 404; paging; colour choice; sold-out state; catalogue mode shows call and messenger buttons; works without JS; query-count test. |
| F-SHP-04 | Cart | PILOT | 03 | Cookie with ids and quantities only; add, change, remove without JS; min/step/stock rules; a changed price or missing stock is shown to the buyer; a tampered or foreign-tenant id is dropped; at most 30 lines; count in the header; `no-store`. |
| F-SHP-05 | Shop settings and shipping methods | PILOT | 01 | Hero, shipping methods CRUD, gateway credentials write-only and encrypted, trust badge id; online ordering can be switched on only when credentials, an active shipping method and the published terms and returns pages exist; owner only; audited without the secret. |
| F-SHP-06 | Checkout and order creation | PILOT | 04, 05 | Fields validated and normalized (mobile, 10-digit postal code); Origin check, form token, rate limit; totals computed on the server with the rounding rule (table-driven tests with fractions of a metre); order, lines and stock reservation in one transaction; **two simultaneous checkouts for the last stock: exactly one succeeds**; double submit creates one order; changed price asks for confirmation. A product or colour that was ordered can no longer be deleted (the rest of F-SHP-02). |
| F-SHP-07 | Payment gateway contract and adapter | PILOT | 01 | `IPaymentGateway` with `StartAsync`/`VerifyAsync`, results `Succeeded/NotPaid/Unknown`; fake gateway page for development (cannot be enabled in Production); one real adapter with explicit currency unit, timeouts and no retry on start, contract-tested against the provider sandbox. The adapter part is **BLOCKED(Q-23)**; contract and fake are not. |
| F-SHP-08 | Payment return, verification and reconciliation | PILOT | 06, 07 | Flow per SHOP §4. Tests: forged return with no payment; amount taken from the stored payment; repeated and parallel callbacks pay once; another tenant's reference → 404; timeout → stays `Pending`, then the worker completes it; expiry returns stock once; late payment with and without stock; second payment flagged `RequiresRefund`; fake clock. |
| F-SHP-09 | Order management (CMS) | PILOT | 08 | List, filters, search, detail; only the transitions of SHOP §4; `Shipped` needs a tracking code or the choice that there is none, and the code can be corrected while it is shipped; cancel and refund record owner-only, stock returned once; refunds due listed first; packing slip printable; audited. |
| F-SHP-10 | Order SMS | PILOT | 08, FRM-06, FND-10 | Outbox SMS to the owner (code and amount, no buyer data) and to the buyer on `Paid` (code and order link) and `Shipped` (tracking code); queued in the same transaction as the status change; one per event; order flow unaffected when SMS fails. |
| F-SHP-11 | Buyer order page | PILOT | 08 | `/order/{accessToken}` shows status, lines and tracking code; retry payment while `PendingPayment`; unknown token or other tenant → 404; `noindex`, `no-store`, `Referrer-Policy: strict-origin` (with `no-referrer` browsers send forms with `Origin: null`); mobile masked. |
| F-SHP-12 | Store pages and starter template | PILOT | 01, CNT-06, PLT-03 | `StorePage` CRUD and `/p/{slug}`; footer links; provisioning a Shop tenant yields the content of SHOP §8; a page that still holds the placeholder text cannot be published. |
| F-SHP-13 | Shop SEO | PILOT | 03, 12, SEO-01, SEO-03, SEO-04 | Structured data per SHOP §6 with prices equal to the page (test); sitemap has published categories, products and pages; paging canonical; slug change creates a 301 (builds the `Redirect` table and lookup that F-CNT-11 later reuses); SEO fields in the editors. |
| F-SHP-14 | Trust badge in the footer | PILOT | 05, PUB-01 | Per SHOP §7: rendered only with a valid id; CSP widened by exactly one host and only for that tenant (test); no HTML input. |
| F-SHP-15 | Product search and filters | PILOT | 03 | Asked for by the product owner on 2026-12-22. Search by name from every page of the shop: each word has to be in the name, whatever the spelling (yeh/kaf, half-space, alef madda, Persian digits, capitals). `/shop` and category pages filter by category, colour, material, price and in stock, together and without JS; paging and order keep the filters; choices come from published products of the tenant only; a filtered list is `noindex`; signs such as `%` are text; query-count test. |
| F-SHP-16 | Buying without mistakes | PILOT | 04, 06, 08, 11 | Asked for by the product owner on 2026-12-23. Going from the cart to the checkout saves the typed quantities first and stays at a wrong line; another colour keeps the typed quantity and the place on the page, and is named beside the heading; buttons − and + follow the step within minimum and stock; a wrong quantity names the nearest right ones and shows no total; all of that without JS too, except − and +. On a phone a bar with total and button while the button is out of sight. The cart says what was added and what shipping costs from. Checkout: summary beside the form, total from the start, province from a list, first error focused. After the payment: message with the code, next step, steps of the order, copy of the address; SMS only mentioned when it is sent. Phone and messengers on the product page with online ordering too. The page of a refused request (429) looks like the site and leads back. |
| F-SHP-17 | Look of the shop: header, home page, product page | PILOT | 03, 05, 12, 14, 16 | Asked for by the product owner on 2026-12-23. Spacing, font sizes, radius and shadow come from tokens. Header with all categories (`<details>` on a phone), search and cart with its number. Home page in the order hero, categories, featured, three steps, what the shop offers, newest, guides, contact; no product twice, none that is sold out, whole rows; it says only what is true of the shop (test). Cards with equal rows, five colours and the number of the rest, label for sold out; query-count test. Gallery with small pictures, numbers and enlarging, all of it without JS too. Order of the product page (test). Shorter footer in two columns on a phone. Wide pictures below 150 KB on a phone; LCP ≤ 2.5 s, CLS ≤ 0.1. Icon of the tab from the logo or the first letter. No sideways scrolling at 360 px, targets ≥ 44 px. |
| F-SHP-18 | Finding a fabric | PILOT | 15, 17 | Asked for by the product owner on 2026-12-23. Search in name, composition, use, category and colour, names first; filter by use, with a way in from the home page; colours in families by their code; materials of fabrics only; a few choices at once and the rest one step away; active filters with a link to remove each, and all; number of results always there; the order named by what it is; nothing found leads on to fewer filters, categories and contact. All without JS; a filtered list stays `noindex`; spelling makes no difference; query-count test. |
| F-SHP-19 | Buyer sign-in | PILOT | 06, 10, IDN-09 | Asked for by the product owner on 2026-12-23. Sign-in and sign-up in one form: mobile number and a 6-digit code by SMS (2 min, 5 attempts, limits per SECURITY §6), without a password; buying as a guest stays. Everything of SECURITY §2a, with tests: a code and a session of one shop open nothing in another; only hashes stored; sign-out ends the session on the server; the code is in no table and no log; forms of other sites refused; cached pages hold nothing of the buyer. A setting of the owner shows the code on the page instead of sending it, impossible in Production and with a real gateway (test). No link where no code can arrive. Works without JS. |
| F-SHP-20 | Orders and addresses of the buyer | PILOT | 19, 11 | Asked for by the product owner on 2026-12-23. `/account` lists the orders made while signed in and those with the verified number, also from before; those of others never (test). Up to 10 saved addresses: add, change, delete with a question; the first sign-in takes over the last paid one. The checkout offers them, so that a second order needs no typing; the typed one can be kept; an address of someone else is not found. |
| F-SHP-21 | Buying the same again | POST | 20 | A button on an old order puts its lines into the cart, as far as they can be bought now. After launch (product owner, 2026-12-23). |
| F-SHP-22 | Order history and notes | PILOT | 09 | CF-01, CF-09 of [CMS-PRODUCT-REVIEW](CMS-PRODUCT-REVIEW.md). Every step, correction, refund and note with time and name of the staff (a name only of the own tenant); older orders filled from the audit log by the migration (test); cancelling needs a reason; the buyer sees nothing of it but the times of the steps (F-SHP-39, test). |
| F-SHP-23 | Payments without a clear answer | PILOT | 08, 22 | CF-02. All attempts in the order; a queue and a count of the ones that were given up; owner notes the result, which never pays the order (test), or asks the gateway again. |
| F-SHP-24 | Messages that did not arrive | PILOT | 10 | CF-03. State of each SMS in the order; send again, at most 5 times; a tab and a count of failed ones of the last 14 days. |
| F-SHP-25 | Correcting the recipient | PILOT | 22 | CF-04. Name, mobile and address until the order is shipped, validated like the checkout; unsent messages go to the new number; the amount does not change. |
| F-SHP-26 | Orders made by the staff | PILOT | 06, 22 | CF-05, [ADR-0020](../02-architecture/adr/ADR-0020-orders-made-by-staff.md). On the phone or in the shop; stock and rounding like the checkout; a form sent twice makes one order; unpaid ones keep the stock 1, 3 or 7 days; payment by hand once, also with parallel requests (test); never for an order of the site (test); another price by the owner only. |
| F-SHP-27 | Returns and partial refunds | PILOT | 09, 22 | CF-06. Per line quantity, amount, reason and whether it is restocked; never more than was bought and paid, also with parallel requests (test); refund reference now or later; owner only. |
| F-SHP-28 | Quick change of price and stock | PILOT | 02 | CF-07. From the product list, with the protection against a sale or another user at the same time; a changed price is audited. |
| F-SHP-29 | Reports: sales, payments, stock | PILOT | 27 | CR-01, CR-02, CR-03. Numbers by the rules of SHOP §11 (tests); today, 7 days, this month, last month or given Jalali dates; compared with the days before; chart with a table; owner only, the stock for all staff without its value; sales of today and this month on the dashboard of the owner. |
| F-SHP-30 | More reports | PILOT | 29 | CR-04 to CR-09. Best sellers by product, colour or category, net of returns; how long the stock lasts and what nobody bought; what became of the orders of a period, with the reasons; provinces, cities and shipping methods; days from payment to shipping and the late ones; new and returning buyers. The rules of SHOP §11; without amounts for an editor. |
| F-SHP-31 | Excel files | PILOT | 29 | CF-08. Orders, sold lines, products and every report with the filter of the page; numbers are numbers, dates Jalali; a text never becomes a formula (test); owner only; each download is in the audit log. |
| F-SHP-32 | Many orders at once | PILOT | 09 | CF-10. Ticked orders start to be prepared together, or are printed as slips, one on each page; one page for tracking codes one after the other; an order that cannot move is named and does not stop the others. |
| F-SHP-33 | Changing many prices, copying a product | PILOT | 02, 28 | CF-11, CF-14. Percent or amount for a category or ticked products, rounded, with a list of old and new prices before it is done; refused as a whole when a price changed since (test); each price audited; owner only. A copy is a draft without stock, stored only when it is saved. |
| F-SHP-34 | Low stock | PILOT | 02, 29 | CF-12. One limit for the shop, another or none for a product; counted on the dashboard with a link to the report; no SMS. |
| F-SHP-35 | Buyers | PILOT | 26, 30 | CF-13. List with search, number and amount of purchases and the last one; the orders of one buyer; earlier purchases on the page of an order (the staff sees the number only). Owner only; no mobile in an address. |
| F-SHP-36 | Free shipping from an amount | PILOT | 05, 06 | CF-15. For each method; the cart says how much is missing; goods alone count; the checkout decides from the database and asks again when the offer ended meanwhile (test). |
| F-SHP-37 | More numbers for new orders | PILOT | 10 | CF-18. Up to three; each different number gets the message once; the form says that each costs an SMS. |
| F-SHP-38 | My orders that answer | PILOT | 20, 22 | AC-01 to AC-09, AF-01, 02, 04, 05 of [ACCOUNT-PRODUCT-REVIEW](ACCOUNT-PRODUCT-REVIEW.md), design in [ACCOUNT-UX-PLAN](ACCOUNT-UX-PLAN.md). Asked for by the product owner on 2026-12-23. Each order says what comes next, until when to pay and which money goes back; pictures of what was bought; more than three orders can be separated (test: each part, unknown names, pages, nobody else's); the tracking code can be copied; signing out everywhere asks first. |
| F-SHP-39 | Order page that helps | PILOT | 11, 22, 25 | AC-10 to AC-18, AF-01 to 04, 06, 07, 09. The same sentence as the list; the day of each step but no name, note or reason (test); a sale over the counter has no steps and no address (test); lines with picture, price of a unit and a link to the colour while it is for sale (test); how to reach the shop, and the return terms after delivery; the way back to "my orders" only for the buyer of the order (test). |
| F-SHP-40 | Addresses under control | PILOT | 20 | AC-19 to AC-24, AF-08. Saving, deleting and choosing are confirmed; one address is marked for the next purchase and the checkout starts with it, chosen by its buyer only (test); equal ones are kept once (test); hints for number, address and postal code, in the checkout too; says that placed orders do not change, and why nothing can be added at ten. |
| F-SHP-41 | Footer of the site | PILOT | 12, 14, 17 | Asked for by the product owner on 2026-12-23. Titled columns for shopping (at most 6 categories), pages with "my orders", and contact with the social networks (as icons since F-CNT-18); a column exists only when the shop has something for it (test); trust badge beside the name; copyright line; targets of 44 px, no overflow at 320 px, no finding of axe. |
| F-SHP-42 | Tape measure for choosing a length | PILOT | 04, 16 | Asked for by the product owner on 2026-12-23 ([METRE-PICKER](../03-design/METRE-PICKER.md) §3, §4). On the page of a fabric sold by the metre: a tape that is pulled under a needle, with cloth in the chosen colour; it stops only at lengths that can be bought, and never beyond the stock. The number stays a field that is typed in and works without JS (test). "2/5", "2.5" and "2.5 metres" are read, "1,5" is not, prices stay strict (test). At the largest quantity the page says that this is all there is (test). Up to five quick choices, only what can be bought (test). Pieces and the cart keep the short field (test). Targets of 44 px, no overflow at 320 px, vertical swipes scroll the page, reduced motion respected. |
| F-SHP-43 | "How much do I need?" | PILOT | 42 | METRE-PICKER §5, §6. Clothes, curtain and tablecloth, offered by the text about the use of the fabric; all three when it says nothing (test); the garment it names first (test); width from the product, asked for without one (test). No drop-down. Always rounded up to what is sold; with too little stock nothing is chosen, and the colours that have enough or the ways to reach the shop are offered. |
| F-SHP-44 | Numbers of that guide in the panel | PILOT | 43, IDN-06 | `/shop/length-guide` for owner and editor (test): metres per garment for 110 and 150 cm, percent per size and for patterns, each garment and the whole guide on or off; wrong numbers name their field (test); two people at once do not overwrite each other (test); per tenant (test). Without a row or its table the first numbers count, and the page of a product works (test). |
| F-SHP-45 | Sale of products for a period | PILOT | 03, 13, 18 | Asked for by the product owner on 2026-12-23 ([DISCOUNT-PRODUCT-PLAN](DISCOUNT-PRODUCT-PLAN.md), design in [DISCOUNTS](../03-design/DISCOUNTS.md)). The real price crossed out beside the new one, the same on the home page, lists, product, cart and in the structured data (test); begins and ends at its moment, also on a page that is cached (test); sorting and filtering by the price of now (test); `/shop?sale=1`, a link in the menu and a part of the home page while there is a sale (test). |
| F-SHP-46 | Cheaper by length or number | PILOT | 45 | Up to five steps, shown on the page of the product and used by the live total; the cart says how much more reaches the next step, only when the stock has it (test); right without JS (test). |
| F-SHP-47 | Discount code and discount of the purchase | PILOT | 06, 45 | Rules R-01 to R-20. The better one of the two counts (test); minimum, most, number of uses, once per buyer, first purchase, one mobile (tests); two orders at once for the last use: one is refused and keeps no stock (test); the amount at the gateway is the one that was shown (test); a wrong code says why (test); a code typed but not applied is applied before the order (test); tries are limited (test). |
| F-SHP-48 | Discounts in the panel | PILOT | 45, 46, 47 | `/shop/discounts` for the owner only (test): all four kinds, preview with a real product before saving (test), end at once, copy, delete only without orders (test); per tenant (test); in the audit log (test). |
| F-SHP-49 | Discounts in orders, returns and reports | PILOT | 27, 29, 31, 47 | The order keeps its prices and discounts whatever happens later; a return gives back what was paid; sales, Excel and the report of the discounts count the net amount (test); an order by phone starts with the price of the site (test). |

## F-DOM — Domains

| ID | Feature | Pri | Dep | Acceptance criteria |
|---|---|---|---|---|
| F-DOM-01 | `TenantDomain` + resolver + cache | MVP | PLT-01, FND-04 | Normalization rules per DOMAIN-MANAGEMENT §1; only `Active` hosts resolve; TTL 60 s + negative cache 15 s; invalidation on change via ADR-0014 `domains` tag; tests with spoofed forwarded host headers ignored. |
| F-DOM-02 | Platform subdomain handling | MVP | 01, PUB-01 | `{slug}.{platform-domain}` created at provisioning; reserved labels never resolve to tenants; `cms.` host excluded from tenant resolution; local `orak.localhost` works in dev. |
| F-DOM-03 | Custom domain add & DNS verification | MVP | 01, IDN-06 | Owner adds domain (plan-gated); instructions with copy buttons; `DomainVerificationWorker` verifies TXT via fake/real `IDnsLookup`; statuses update in UI; 7-day failure; "Check now" rate-limited; duplicate host across tenants rejected; audited. |
| F-DOM-04 | Primary domain & redirects | MVP | 03, PUB-01 | Owner sets primary among `Active`; other hosts 301 to primary preserving path/query (except ACME/health/internal); canonical/sitemap use primary; platform subdomain `noindex` once custom primary active. |
| F-DOM-05 | Automated TLS for custom domains | BLOCKED(Q-06) | 03 | Proxy "ask" endpoint allows only verified hosts; certificate issued/renewed automatically; status moves to `Active`; abuse test: unknown host gets no cert. |
| F-DOM-06 | Manual certificate fallback flow | MVP | 03 | Super Admin tool to mark `ProvisioningCertificate → Active` with reason (audited); runbook for installing cert; host unserved until Active. |
| F-DOM-07 | Domain release & takeover protection | POST | 03, PLT-05 | Re-verification worker (24 h; 7 failures notify; 30 days `Failed`); removed domains held 30 days before reuse; archiving a tenant disables hosts; tests for takeover scenario. |
| F-DOM-08 | Super Admin domain overview | POST | 03, PLT-02 | Cross-tenant list with status/last check/failure reason; force re-check; manual state set (audited). |

## F-SEO — SEO

| ID | Feature | Pri | Dep | Acceptance criteria |
|---|---|---|---|---|
| F-SEO-01 | Head metadata (title, description, canonical, OG/Twitter, robots) | MVP | PUB-02 | Fallback chain per SEO-PWA §1.1; canonical on primary host; `noindex` rules; OG image variant; unit tests for builder; `lang=fa`. |
| F-SEO-02 | SEO fields in editors | MVP | 01, CNT-07 | SEO tab for pages/products/courses with counters + SERP preview; validation limits; saved in draft/entities. |
| F-SEO-03 | Sitemap & robots | MVP | 01, PUB-03 | Per SEO-PWA §1.2 (uses the primary domain once F-DOM-04 exists, otherwise the platform subdomain); includes only published, indexable URLs per vertical; excludes preview/forms; invalidated on publish; large-list test; non-primary hosts disallow. |
| F-SEO-04 | JSON-LD builders | MVP | 01 | Generators per SEO-PWA §1.3 emit only existing data; script-safe encoding test (`</script>` in names); consumed by BAK-10/CKT-10. |
| F-SEO-05 | Clean URLs | MVP | PUB-02 | No-trailing-slash redirect, lower-case Latin normalization, percent-encoded Unicode in output, 301 http→https and non-primary→primary. |

## F-PWA — Progressive Web App

| ID | Feature | Pri | Dep | Acceptance criteria |
|---|---|---|---|---|
| F-PWA-01 | Dynamic manifest | MVP | CNT-12, PUB-01 | `/manifest.webmanifest` per tenant host with values per SEO-PWA §2.1; valid JSON; reflects settings changes within 1 h (cache invalidated on change); not linked while the tenant is in setup. |
| F-PWA-02 | App icons from logo | MVP | MED-02, CNT-01 | 192, 512, maskable and Apple (180) icons from a logo that is about square, in its own background colour or white; first letter of the name otherwise; a change of logo, colour or name is seen at once (SEO-PWA §2.1). |
| F-PWA-03 | Service worker | POST | 01 | `/sw.js` strategies per §2.2; per-tenant cache name/version; bypass rules; Playwright test: visited pages available offline, forms never cached. |
| F-PWA-04 | Offline page | POST | 03 | `/offline` themed page with business name/phone/address; shown for uncached navigations when offline (Playwright). |
| F-PWA-05 | Install hint | MVP | 01, 02 | Small closable bar on phones: a button where the browser sends `beforeinstallprompt`, the two steps on an iPhone; from the third page on, never on a page of a purchase or in the installed site; remembered dismissal; CSP-safe (SEO-PWA §2.3). Moved before launch by the product owner on 2026-12-23. |
| F-PWA-06 | Web push notifications | POST (Q-11) | – | Not in MVP; listed for traceability. |

## F-SUB — Subscriptions

| ID | Feature | Pri | Dep | Acceptance criteria |
|---|---|---|---|---|
| F-SUB-01 | Plans & limit model | MVP | PLT-01 | Plan CRUD (SuperAdmin) with `LimitsJson` validated against required keys (BUSINESS-MODEL §2); `ILimitService` API; seed placeholder `Trial` plan; values configurable (Q-01). |
| F-SUB-02 | Subscription assignment & manual payments | MVP | 01, PLT-04 | SuperAdmin assigns/changes plan, records `SubscriptionPayment(Manual)`, extends period; status per transitions; all audited. |
| F-SUB-03 | Subscription status worker | MVP | 02 | Daily transitions by date incl. grace config; idempotent; fake-clock tests for every transition path. |
| F-SUB-04 | Limit & status enforcement | BLOCKED(Q-01,Q-02) | 01, 03 | Hard-block with Persian message on exceeding limits (pages, products, courses, branches, users, domains, storage); `Expired`/`PastDue` behaviours per A-16 (default) — implemented behind a config switch until Q-02 confirmed; existing data never deleted. |
| F-SUB-05 | Owner subscription page | MVP | 02, IDN-06 | Owner sees plan, status, period end, limit usage; read-only. |
| F-SUB-06 | Payment gateway integration | POST (Q-09) | 02 | `IPaymentGateway` initiate/verify; listed for traceability. |

## F-OPS — Delivery and Operations

| ID | Feature | Pri | Dep | Acceptance criteria |
|---|---|---|---|---|
| F-OPS-01 | CI/CD pipeline | MVP | FND-05 | PR gates per TESTING-STRATEGY §5; publish artifacts + migration bundle; staging auto-deploy; prod manual approval; documented rollback. |
| F-OPS-02 | Backups & restore rehearsal | MVP | OPS-01 | Schedules per DEPLOYMENT §6 running; encrypted offsite copy; restore rehearsal passes with measured RTO ≤ 4 h and recorded in runbook. |
| F-OPS-03 | Monitoring, alerts, runbooks | MVP | FND-08 | Signals per DEPLOYMENT §7 live; isolation-exception alert tested; runbooks for each alert under `docs/runbooks/`. |
| F-OPS-04 | Load & performance tests | POST | PUB-04, BAK-05 | Scripted load for Public (cached/uncached) and CMS; Lighthouse CI on seeded tenants meeting DESIGN-SYSTEM §6 budgets; capacity assumptions (Q-18) updated. |
| F-OPS-05 | Security verification | MVP | all MVP | SECURITY §11 checklist completed and recorded; fixes done or accepted risks documented. |
| F-OPS-06 | Pilot onboarding | MVP | all MVP | One Bakery tenant live on production for 2 weeks per MVP-SCOPE §5 (a Cooking Teacher pilot follows in R1.1); feedback logged as new feature ids. |
| F-OPS-07 | Tenant export tool | POST (Q-19) | – | Traceability only. |

---

## Cross-cutting acceptance criteria (apply to every feature)

1. Isolation suite and architecture tests green.
2. Persian UI strings in resx; RTL verified.
3. DoD checklist complete.
