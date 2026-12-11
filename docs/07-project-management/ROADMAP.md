# Roadmap

> References feature IDs from [FEATURES.md](FEATURES.md) (single owner of scope and acceptance criteria — **not repeated here**). Each phase ends with a **demoable, tested increment** and exit gate. Within a phase, features are ordered so each is independently testable. No dates are given: the team size and velocity are unknown; estimate after Phase 0.
>
> Implementation **must not start** until the documentation package is approved by the product owner.

## Phase overview

| Phase | Theme | Features | Exit gate (demo + tests) |
|---|---|---|---|
| **0** | Foundation | F-FND-01 → 09 | Two apps boot; DB + tenancy infra; isolation & architecture suites green in CI; Blazor circuit spike decision recorded |
| **1** | Identity & Platform core | F-IDN-01 → 08, F-PLT-01 → 03, F-PLT-07, F-PLT-08, F-SUB-01 | SuperAdmin logs in, provisions a tenant (service-level), owner logs in to an empty CMS; matrix tests green |
| **2** | Super Admin UI & tenant lifecycle | F-PLT-02, 04, 05, 06, F-SUB-02, 03, 05, F-DOM-01, 02 | Super Admin manages tenants end-to-end on `*.orak.localhost`; suspend/archive proven; support access audited |
| **3** | Media | F-MED-01 → 04, 06 | Owner uploads/organizes images; variants generated; usage tracking; hostile-upload fixtures rejected |
| **4** | Content engine & public rendering | F-CNT-01, 02, 03, 04, 12 · F-PUB-01, 02, 04, 05, 06 · F-MED-05 · F-SEO-01, 05 | Pages and core-A blocks can be stored; the public renderer serves a published version (seeded by test fixtures/dev seeder), themed, cached and invalidated; editor UI and the publish workflow follow in Phase 5 |
| **5** | Editor & publishing | F-CNT-05, 06, 07, 08, 09, 10, 11, 13 · F-SEO-02 | Full page lifecycle (edit → preview → publish → rollback) with cache invalidation; public site live per tenant |
| **6** | Forms & inbox | F-FRM-01 → 08 | Contact form → inbox → status → email (fake sender), anti-spam paths tested |
| **7** | Bakery vertical | F-BAK-01 → 10 · F-PUB-03 · F-SEO-03, 04 | Bakery pilot site complete on staging: catalog, branches, cake/order requests, SEO |
| **8** | Cooking Teacher vertical | F-CKT-01 → 10 | Cooking pilot site complete on staging |
| **9** | Domains | F-DOM-03, 04, 06, 07, 08 (F-DOM-05 when unblocked) | Custom domain verified, primary redirect, takeover tests green; TLS automated or manual runbook proven |
| **10** | PWA | F-PWA-01 → 05 | Lighthouse installable + offline page on pilot tenants |
| **11** | Subscription enforcement & hardening | F-SUB-04, F-MED-07, F-OPS-01 → 05 | Limits enforced, backups/monitoring live, load/perf and security checklist done |
| **12** | Pilot & launch | F-OPS-06 | MVP exit criteria in MVP-SCOPE §5 met |
| **Post-MVP** | — | F-PWA-06, F-SUB-06, F-OPS-07, items in MVP-SCOPE §4 | Re-plan after pilot |

> F-OPS-01 (CI/CD) should be started with Phase 0 for PR gates and completed (deploy stages) in Phase 11; F-OPS-02/03 may begin as soon as a staging environment exists (earliest after Phase 2). Practical rule: **set up staging by the end of Phase 2.**

## Sequencing rationale

1. **Isolation before features** (Phases 0–1): every later entity inherits the tested safety net.
2. **Vertical-independent core before verticals**: media → blocks → pages → publishing give both verticals the same engine; verticals then add entities + blocks + forms.
3. **Forms before verticals** because both verticals' requests reuse `FormSubmission`.
4. **Domains and PWA after the site works** on platform subdomains; they are additive.
5. **Subscription enforcement late**: limit *values* are unknown (Q-01); the mechanism is built early (F-SUB-01) and enforced once policy is decided.

## Dependencies on open questions

| Question | Needed by phase | Fallback |
|---|---|---|
| Q-05 hosting, Q-07 platform domain | Phase 2 (staging) / 9 | Develop on `orak.localhost`; stage on any Linux/Windows VM |
| Q-06 TLS automation | Phase 9 | Manual cert flow (F-DOM-06) |
| Q-01, Q-02 plans & expiry | Phase 11 | Placeholder plan, A-16 behaviour behind config switch |
| Q-03 self-signup | none (post-MVP) | Super Admin provisions |
| Q-08 legal | Phase 12 | Launch gate |
| Q-21 SMTP provider | Phase 6 (real sending) | Fake sender in tests; outbox queues |
| Q-12 map provider | post-MVP | link-out only |
| Q-09/Q-10/Q-11 gateway/SMS/push | post-MVP | Manual/email only |

## Risks

| ID | Risk | Likelihood/Impact | Mitigation | Checkpoint |
|---|---|---|---|---|
| R-01 | Blazor Server circuits unstable on Iranian networks | M/H | Spike F-FND-06 first; autosave; fall-back ADR to WASM+API | Phase 0 |
| R-02 | Tenant isolation defect | L/Critical | 3 layers, reflection tests, allow-listed bypasses, code review rule | every PR |
| R-03 | ACME/Let's Encrypt unreachable or slow from hosting/`.ir` | M/M | Manual cert fallback; early test in staging | Phase 2/9 |
| R-04 | Hosting restrictions (no reverse proxy / background services / SQL features) | M/H | Q-05 answered early; keep infra abstractions (`IFileStorage`, workers in CMS) | before Phase 2 |
| R-05 | Foreign dependency inadvertently loaded (fonts, CDN, NuGet restore blocked) | M/M | CSP tests, offline-restorable NuGet cache / internal mirror | Phase 0 |
| R-06 | Image library license/perf issue | L/M | License review in F-MED-02; swap behind interface | Phase 3 |
| R-07 | Scope creep toward e-commerce | M/M | MVP-SCOPE exclusions; ADR-0008 boundary | continuous |
| R-08 | Persian typography/RTL regressions | M/M | RTL screenshot tests, logical CSS only | continuous |
| R-09 | Spam on public forms without reCAPTCHA | M/M | Layered defences; self-hosted captcha fallback feature if needed | Phase 6 + pilot |
| R-10 | Limit values/policies not decided in time | M/M | Config-driven; defaults documented | Phase 11 |

## Working agreement for AI-assisted implementation

One feature id per session/PR · read [AGENTS.md](../../AGENTS.md) first · update the owning docs in the same PR · stop and ask when an open question (Q-xx) blocks the feature instead of choosing a default silently.
