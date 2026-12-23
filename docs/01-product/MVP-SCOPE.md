# MVP Scope

> **Owner of:** what is in and out of the MVP. Feature IDs and acceptance criteria: [FEATURES.md](../07-project-management/FEATURES.md). Order of delivery: [ROADMAP.md](../07-project-management/ROADMAP.md).

## 1. MVP definition

The MVP (launch) is **Bakery-first**: it is reached when a Super Admin can provision a Bakery tenant; each tenant's owner can log into their own isolated CMS, build and publish pages from blocks, manage vertical content, upload media, receive and process visitor requests; the public site is reachable on a platform subdomain and a custom domain, is SEO-ready and has a per-tenant web manifest; and subscription status can be managed. The **Cooking Teacher** vertical is committed for **Release 1.1**, right after launch, on the same engine (`R1.1` in FEATURES.md). Rationale: reach the first paying customer sooner and let pilot feedback correct the shared core before a second vertical depends on it.

**Shop pilot (decided 2026-12-22):** one fabric shop with online payment is delivered **before** the Bakery launch, for a customer deadline of 2027-01-21. It uses a reduced set of the features below plus `F-SHP-*`; the set, the deferrals and the checkpoints are in [ROADMAP.md](../07-project-management/ROADMAP.md#shop-pilot-one-month-plan). The scope in §2–§5 still defines the Bakery launch that follows.

## 2. In scope

| Area | In MVP |
|---|---|
| Tenancy | Shared-DB isolation (3 layers), host-based resolution, tenant provisioning by Super Admin, suspend/archive |
| Auth | Identity login (mobile + password), roles `SuperAdmin`/`TenantOwner`/`TenantEditor`, lockout, password change/reset by admin, **self-service password reset via SMS OTP** ([ADR-0013](../02-architecture/adr/ADR-0013-sms-notifications-and-otp.md)), user management for owners |
| Super Admin | Tenant list/create/edit/suspend, plans, manual subscriptions/payments, platform audit log viewer, manual certificate activation for custom domains |
| Content | Pages (Home + Standard), block builder (MVP block set in [BLOCK-SYSTEM.md](../03-design/BLOCK-SYSTEM.md)), draft/publish/unpublish/restore previous version, menus (header/footer), automatic redirects on slug change, site settings, mobile contact bar (call + one messenger), announcement bar |
| Themes | Code-defined themes (`orak-base` + `orak-bakery` at launch; `orak-chef` in R1.1), token overrides (colors, font choice among bundled fonts, radius, logo), live preview |
| Media | Upload, validation, variants (WebP), library with search, alt text, usage tracking, quota |
| Forms | Contact form + vertical request forms, inbox, status workflow, notes, **SMS notification to the owner** + optional email, anti-spam |
| Bakery | Categories, products, galleries, availability & dietary badges, branches, opening hours, cake request form, order request form, bakery blocks |
| Cooking Teacher (**R1.1**, right after launch) | Instructor profile, specialties, experience, course categories, courses, curriculum, registration form, blocks |
| Domains | Platform subdomain, custom domain add/verify (DNS TXT), primary domain & redirects, TLS (automated if feasible, else operator-assisted) |
| SEO | Per-page and per-entity meta, Open Graph, canonical, `sitemap.xml`, `robots.txt`, JSON-LD (LocalBusiness/Bakery, Product-lite, Course, Person), clean Unicode URLs |
| PWA | Per-tenant dynamic manifest and icons from logo, so the site can be added to the home screen and a small install hint on phones (service worker and offline page are post-MVP, decided 2026-12-14; the hint was moved back in on 2026-12-23) |
| Subscriptions | Plans with limit dimensions, subscription status, manual payment records, limit enforcement, expiry behaviour (A-16) |
| Ops | Health checks, structured logs, backups, deployment pipeline, monitoring/alerts |
| Language | Persian only (A-01) |

## 3. Explicitly out of scope (MVP)

- E-commerce in Bakery and Cooking Teacher: cart, checkout, online payment for products/courses, inventory, shipping, discounts, invoices to visitors. (The Shop vertical has its own scope: [SHOP.md](../04-modules/SHOP.md) §1 and §9.)
- Online course delivery (video hosting, LMS, quizzes, student accounts, certificates).
- Visitor accounts/login on public sites. (Except the buyers of a shop, [ADR-0019](../02-architecture/adr/ADR-0019-buyer-sign-in.md).)
- Generic form builder; custom fields per tenant.
- Custom CSS/JS/HTML injection; third-party scripts (analytics snippets) by tenants.
- Multi-language content, LTR languages (A-01); Gregorian calendar option (Q-13).
- Web push notifications (Q-11); OTP (password-less) login to the CMS, 2FA, SMS to visitors, marketing SMS.
- Public self-signup (Q-03, A-08); automated payment gateway billing (Q-09).
- Multiple verticals per tenant (A-03); multiple instructors (A-04); multiple users with custom permissions (Q-14).
- Blog/news module, comments, reviews/ratings, newsletter, search on public site.
- Public REST API / webhooks / integrations marketplace.
- Interactive map embeds (Q-12), online booking calendar/availability, table reservations.
- Per-tenant data export/restore tooling (Q-19) — manual operator procedure only.
- Horizontal scaling, CDN, multi-region.
- Super Admin "support access" into a tenant CMS (F-PLT-06), tenant-facing activity log, page version history UI (F-CNT-13), domain re-verification/takeover hold (F-DOM-07), cross-tenant domain overview (F-DOM-08), OpenTelemetry metrics pipeline.
- Page scheduling (publish at future time).
- Deferred on 2026-12-14 to reach launch sooner: service worker and offline page (F-PWA-03/04), manual redirect management UI (F-CNT-16; automatic slug-change redirects stay in MVP), scripted load and performance tests (F-OPS-04; Lighthouse budgets are still checked manually per §5).
- Visual drag-and-drop on a live canvas (the editor is a structured list-based block editor with live preview — see [CMS-UX.md](../03-design/CMS-UX.md)).

## 4. Post-MVP candidates (not committed)

The deferred items in §3 last bullet are the first candidates. Page scheduling · blog module · OTP login / 2FA · web push (after Q-11) · gateway billing (after Q-09) · self-signup (after Q-03) · interactive maps (after Q-12) · third vertical (e.g. restaurant, salon) · tenant export/restore · multi-language · per-tenant analytics dashboard · CDN.

From the 2026-12 feature research (common on strong bakery and cooking-class sites, deliberately not in MVP): confirmation SMS to the visitor with the reference code · visitor request-status lookup by reference code · holiday/special-hours calendar per branch · seasonal collections (Nowruz, Yalda) beyond categories · for Cooking Teacher: structured course sessions with seats left and waitlist, private/corporate class requests, recipe pages (SEO content), video previews from a domestic host (needs an ADR for the embed), student-work gallery per course · gift vouchers (needs payments, ADR-0008).

## 5. MVP exit criteria

1. All features tagged `MVP` in [FEATURES.md](../07-project-management/FEATURES.md) meet their acceptance criteria and [DEFINITION-OF-DONE.md](../06-development/DEFINITION-OF-DONE.md).
2. Tenant isolation test suite is green and a manual penetration checklist ([SECURITY.md](../02-architecture/SECURITY.md) §Pre-launch checklist) is signed off.
3. One Bakery pilot tenant runs on production infrastructure for 2 weeks without Sev-1 incidents (a Cooking Teacher pilot is the R1.1 exit criterion).
4. Backup restore has been rehearsed successfully ([DEPLOYMENT.md](../06-development/DEPLOYMENT.md)).
5. Lighthouse (mobile, throttled) on pilot public pages: Performance ≥ 90, SEO ≥ 95, Accessibility ≥ 90 (manual run); valid per-tenant web manifest.
6. Open questions Q-01, Q-02, Q-07, Q-08 are answered (Q-05 and Q-10 are) (launch-blocking); the rest may remain open.
