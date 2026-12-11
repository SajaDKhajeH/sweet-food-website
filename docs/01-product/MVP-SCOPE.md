# MVP Scope

> **Owner of:** what is in and out of the MVP. Feature IDs and acceptance criteria: [FEATURES.md](../07-project-management/FEATURES.md). Order of delivery: [ROADMAP.md](../07-project-management/ROADMAP.md).

## 1. MVP definition

The MVP is reached when a Super Admin can provision a Bakery tenant **and** a Cooking Teacher tenant; each tenant's owner can log into their own isolated CMS, build and publish pages from blocks, manage vertical content, upload media, receive and process visitor requests; the public site is reachable on a platform subdomain and a custom domain, is SEO-ready and installable as a PWA; and subscription status can be managed.

## 2. In scope

| Area | In MVP |
|---|---|
| Tenancy | Shared-DB isolation (3 layers), host-based resolution, tenant provisioning by Super Admin, suspend/archive |
| Auth | Identity login (mobile + password), roles `SuperAdmin`/`TenantOwner`/`TenantEditor`, lockout, password change/reset by admin, user management for owners |
| Super Admin | Tenant list/create/edit/suspend, domain oversight, plans, manual subscriptions/payments, audit log viewer, audited "support access" into a tenant's CMS ([MULTITENANCY.md](../02-architecture/MULTITENANCY.md) §6) |
| Content | Pages (Home + Standard), block builder (MVP block set in [BLOCK-SYSTEM.md](../03-design/BLOCK-SYSTEM.md)), draft/publish/unpublish/rollback, menus (header/footer), redirects, site settings |
| Themes | Code-defined themes (neutral base + one per vertical), token overrides (colors, font choice among bundled fonts, radius, logo), live preview |
| Media | Upload, validation, variants (WebP), library with search, alt text, usage tracking, quota |
| Forms | Contact form + vertical request forms, inbox, status workflow, notes, email notification, anti-spam |
| Bakery | Categories, products, galleries, branches, opening hours, cake request form, order request form, bakery blocks |
| Cooking Teacher | Instructor profile, specialties, experience, course categories, courses, curriculum, registration form, blocks |
| Domains | Platform subdomain, custom domain add/verify (DNS TXT), primary domain & redirects, TLS (automated if feasible, else operator-assisted) |
| SEO | Per-page and per-entity meta, Open Graph, canonical, `sitemap.xml`, `robots.txt`, JSON-LD (LocalBusiness/Bakery, Product-lite, Course, Person), clean Unicode URLs |
| PWA | Per-tenant dynamic manifest, icons from logo, service worker with static/asset caching and offline page, install prompt hint |
| Subscriptions | Plans with limit dimensions, subscription status, manual payment records, limit enforcement, expiry behaviour (A-16) |
| Ops | Health checks, structured logs, backups, deployment pipeline, monitoring/alerts |
| Language | Persian only (A-01) |

## 3. Explicitly out of scope (MVP)

- E-commerce: cart, checkout, online payment for products/courses, inventory, shipping, discounts, invoices to visitors.
- Online course delivery (video hosting, LMS, quizzes, student accounts, certificates).
- Visitor accounts/login on public sites.
- Generic form builder; custom fields per tenant.
- Custom CSS/JS/HTML injection; third-party scripts (analytics snippets) by tenants.
- Multi-language content, LTR languages (A-01); Gregorian calendar option (Q-13).
- Web push notifications (Q-11); SMS notifications/OTP (Q-10).
- Public self-signup (Q-03, A-08); automated payment gateway billing (Q-09).
- Multiple verticals per tenant (A-03); multiple instructors (A-04); multiple users with custom permissions (Q-14).
- Blog/news module, comments, reviews/ratings, newsletter, search on public site.
- Public REST API / webhooks / integrations marketplace.
- Interactive map embeds (Q-12), online booking calendar/availability, table reservations.
- Per-tenant data export/restore tooling (Q-19) — manual operator procedure only.
- Horizontal scaling, CDN, multi-region.
- Page scheduling (publish at future time).
- Visual drag-and-drop on a live canvas (the editor is a structured list-based block editor with live preview — see [CMS-UX.md](../03-design/CMS-UX.md)).

## 4. Post-MVP candidates (not committed)

Page scheduling · blog module · SMS notifications (after Q-10) · web push (after Q-11) · gateway billing (after Q-09) · self-signup (after Q-03) · interactive maps (after Q-12) · third vertical (e.g. restaurant, salon) · tenant export/restore · multi-language · per-tenant analytics dashboard · CDN.

## 5. MVP exit criteria

1. All features tagged `MVP` in [FEATURES.md](../07-project-management/FEATURES.md) meet their acceptance criteria and [DEFINITION-OF-DONE.md](../06-development/DEFINITION-OF-DONE.md).
2. Tenant isolation test suite is green and a manual penetration checklist ([SECURITY.md](../02-architecture/SECURITY.md) §Pre-launch checklist) is signed off.
3. Two pilot tenants (one per vertical) run on production infrastructure for 2 weeks without Sev-1 incidents.
4. Backup restore has been rehearsed successfully ([DEPLOYMENT.md](../06-development/DEPLOYMENT.md)).
5. Lighthouse (mobile, throttled) on pilot public pages: Performance ≥ 90, SEO ≥ 95, Accessibility ≥ 90, PWA installable.
6. Open questions Q-01, Q-02, Q-05, Q-07, Q-08 are answered (launch-blocking); the rest may remain open.
