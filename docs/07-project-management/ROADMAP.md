# Roadmap

> References feature IDs from [FEATURES.md](FEATURES.md) (single owner of scope and acceptance criteria — **not repeated here**). Each phase ends with a **demoable, tested increment** and exit gate. Within a phase, features are ordered so each is independently testable. No dates are given: the team size and velocity are unknown; estimate after Phase 0.
>
> The product owner asked for implementation to start on 2026-12-12.

## Phase overview

| Phase | Theme | Features | Exit gate (demo + tests) |
|---|---|---|---|
| **0** | Foundation | F-FND-01 → 10 (F-FND-10 real adapter when Q-10 is answered) | Two apps boot; DB + tenancy infra; isolation & architecture suites green in CI; Blazor circuit spike decision recorded |
| **1** | Identity & Platform core | F-IDN-01 → 09, F-PLT-01, 03, 07, 08, F-SUB-01 | SuperAdmin logs in, provisions a tenant (service-level), owner logs in to an empty CMS; matrix tests green |
| **2** | Super Admin UI & tenant lifecycle | F-PLT-02, 04, 05, F-SUB-02, 03, 05, F-DOM-01, 02 | Super Admin manages tenants end-to-end on `*.orak.localhost`; suspend/archive proven |
| **3** | Media | F-MED-01 → 04, 06 | Owner uploads/organizes images; variants generated; usage tracking; hostile-upload fixtures rejected |
| **4** | Content engine & public rendering | F-CNT-01, 02, 03, 04, 12 · F-PUB-01, 02, 04, 05, 06 · F-MED-05 · F-SEO-01, 05 | Pages and core-A blocks can be stored; the public renderer serves a published version (seeded by test fixtures/dev seeder), themed, cached and invalidated; editor UI and the publish workflow follow in Phase 5 |
| **5** | Editor & publishing | F-CNT-05, 06, 07, 08, 09, 10, 11, 14, 15 · F-SEO-02 | Full page lifecycle (edit → preview → publish → rollback) with cache invalidation; public site live per tenant |
| **6** | Forms & inbox | F-FRM-01 → 09 | Contact form → inbox → status → SMS + email (fake senders), anti-spam paths tested |
| **7** | Bakery vertical | F-BAK-01 → 11 · F-PUB-03 · F-SEO-03, 04 | Bakery pilot site complete on staging: catalog, branches, cake/order requests, SEO |
| **8** | *(intentionally empty: Cooking Teacher moved to Phase 13, R1.1; numbers kept stable for cross-references)* | – | – |
| **9** | Domains | F-DOM-03, 04, 06 (F-DOM-05 when unblocked) | Custom domain verified, primary redirect, takeover tests green; TLS automated or manual runbook proven |
| **10** | PWA | F-PWA-01, 02 | Valid manifest and icons on pilot tenants (service worker/offline/install hint are post-MVP) |
| **11** | Subscription enforcement & hardening | F-SUB-04, F-MED-07, F-OPS-01, 02, 03, 05 | Limits enforced, backups/monitoring live, security checklist done (load tests F-OPS-04 post-MVP) |
| **12** | Bakery pilot & launch | F-OPS-06 | MVP exit criteria in MVP-SCOPE §5 met |
| **13** | Cooking Teacher vertical (R1.1) | F-CKT-01 → 10 | Cooking pilot tenant live on production for 2 weeks; follows [ADDING-A-VERTICAL.md](../04-modules/ADDING-A-VERTICAL.md) as its first real test |
| **Post-MVP** | — | F-PLT-06, F-CNT-13, F-CNT-16, F-PWA-03, 04, 05, F-OPS-04, F-DOM-07, F-DOM-08, F-PWA-06, F-SUB-06, F-OPS-07, items in MVP-SCOPE §3–4 | Re-plan after pilot |

> F-OPS-01 (CI/CD) should be started with Phase 0 for PR gates and completed (deploy stages) in Phase 11; F-OPS-02/03 may begin as soon as a staging environment exists (earliest after Phase 2). Practical rule: **set up staging by the end of Phase 2.**

## Progress

Phase 0, as of 2026-12-12:

| Feature | State | Remaining |
|---|---|---|
| F-FND-01 Solution skeleton & CI | Implemented | – (CI green on `main` since f20d32b) |
| F-FND-02 SharedKernel | Implemented | – |
| F-FND-03 DbContext & first migration | Implemented | Re-verify collation support on the real host (Q-05) |
| F-FND-04 Tenancy infrastructure | Implemented | `ITenantCache` (MULTITENANCY §3.5) arrives with the first cache |
| F-FND-05 Isolation & architecture tests | Implemented | Real tenant-owned entities and HTTP-level IDOR tests arrive with features |
| F-FND-06 Blazor circuit spike | **Not done** | Needs a manual test from Iranian networks; required before editor UI (Phase 5) |
| F-FND-07 Localization, RTL, Jalali | Implemented | RTL screenshot checks come with E2E |
| F-FND-08 Logging, health, error pages | Implemented | CMS request logs carry `TenantId` (tested with F-IDN-05); the public app follows with host resolution |
| F-FND-09 Options validation | Implemented | – |
| F-FND-10 SMS abstraction | Contract and fake sender | Real adapter **BLOCKED(Q-10)** |

Phase 1, as of 2026-12-14:

| Feature | State | Remaining |
|---|---|---|
| F-IDN-01 Identity setup, roles, seeding CLI | Implemented | SuperAdmin creation is audited; other user and role changes are audited by their own features |
| F-PLT-01 Tenant, Plan, Subscription entities & `AuditLog` | Implemented | Deny UPDATE/DELETE on `AuditLogs` to the app login through a database role at deployment |
| F-IDN-02 Login/logout (CMS) | Implemented | `__Host-` cookie over `http://localhost` checked in headless Edge only |
| F-IDN-03 Lockout & login rate limit | Implemented | No unlock tool; a lock does not end open sessions. Set `TrustedProxies` at deployment (DEPLOYMENT §3). `ForwardedHeaders`, done here for both apps, covers that part of F-PUB-06 |
| F-IDN-04 Forced password change | Implemented | Nothing sets `MustChangePassword` yet (F-PLT-03, F-IDN-07); the change page has not been checked in a real browser (RTL at 360 px and desktop) |
| F-IDN-05 Tenant context from claims & session checks | Implemented | Blocking the login of a suspended tenant is F-PLT-05. The circuit handler is tested by calling it directly with a recording `NavigationManager`, not over a real SignalR connection; the redirect in a browser was checked by hand in headless Edge (as the circuit opens, on a new connection, and on activity after 5 minutes). Circuit limits: SECURITY §2 |
| F-IDN-06 Authorization policies & matrix tests | Implemented | No service calls `IPermissionGuard` yet; each feature adds the call with its service, starting with F-IDN-07. The reload link of the reconnect dialog and the in-circuit access-denied message have not been checked in a real browser |

Next is F-IDN-07.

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
| Q-05 hosting, Q-07 platform domain | Phase 2 (staging) / 9 | Develop on `orak.localhost`; stage on any Linux/Windows VM |
| Q-06 TLS automation | Phase 9 | Manual cert flow (F-DOM-06) |
| Q-01, Q-02 plans & expiry | Phase 11 | Placeholder plan, A-16 behaviour behind config switch |
| Q-03 self-signup | none (post-MVP) | Super Admin provisions |
| Q-08 legal (incl. e-Namad) | Phase 12; start e-Namad application now — it gates Q-09 | Launch gate |
| Q-10 SMS provider | Phase 1 (OTP) / 6 (notifications) for real sending; launch-blocking | Fake `ISmsSender`; outbox queues |
| Q-21 SMTP provider | Phase 6 (real sending) | Fake sender in tests; outbox queues |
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
| R-07 | Scope creep toward e-commerce | M/M | MVP-SCOPE exclusions; ADR-0008 boundary | continuous |
| R-08 | Persian typography/RTL regressions | M/M | RTL screenshot tests, logical CSS only | continuous |
| R-09 | Spam on public forms without reCAPTCHA | M/M | Layered defences; self-hosted captcha fallback feature if needed | Phase 6 + pilot |
| R-10 | Limit values/policies not decided in time | M/M | Config-driven; defaults documented | Phase 11 |

## Working agreement for AI-assisted implementation

One feature id per session/PR · read [AGENTS.md](../../AGENTS.md) first · update the owning docs in the same PR · stop and ask when an open question (Q-xx) blocks the feature instead of choosing a default silently.
