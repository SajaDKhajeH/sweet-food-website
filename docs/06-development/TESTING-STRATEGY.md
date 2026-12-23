# Testing Strategy

> Gate definitions: [DEFINITION-OF-DONE.md](DEFINITION-OF-DONE.md). Isolation requirements: [MULTITENANCY.md](../02-architecture/MULTITENANCY.md) §7. Security checks: [SECURITY.md](../02-architecture/SECURITY.md) §11.

## 1. Pyramid and tools

| Layer | Project | Tooling | What | Speed |
|---|---|---|---|---|
| Unit | `Orak.UnitTests` | xUnit, Shouldly, NSubstitute (or hand-rolled fakes), `FakeTimeProvider` | Pure logic: slug/phone/digit normalization, Jalali conversion, state transitions, block validation/upgrade, sanitizer corpus, SEO builders, limit calculations | ms |
| Integration | `Orak.IntegrationTests` | xUnit, **Testcontainers (SQL Server)**, `WebApplicationFactory` for both web apps | Services against real DB: EF configs, constraints, filters, interceptors, transactions, migrations apply cleanly; HTTP-level endpoint tests, auth, tenant resolution, caching | seconds |
| Architecture | `Orak.ArchitectureTests` | NetArchTest.Rules + reflection/grep | Module dependency matrix, `IgnoreQueryFilters` allow-list, tenant entity conventions, no `DateTime.UtcNow`, no `Html.Raw` outside `SafeHtml`, no hard-coded Persian literals in code, naming of enums | ms |
| Component | `Orak.ComponentTests` | bUnit | CMS components: pickers, block editors, forms, authorization rendering | ms |
| E2E | `Orak.E2ETests` | Playwright (.NET), seeded two-tenant environment | Critical journeys (below), RTL screenshots, PWA install/offline checks | minutes |
| Non-functional | scripts in `/tests/perf` | k6 or `bombardier` (OSS); Lighthouse CI | Load, page budgets | on demand/nightly |

Mocking policy: **never mock the database or EF**. Mock only external boundaries (`IEmailSender`, `ISmsSender`, `IDnsLookup`, `IFileStorage` for pure unit tests, clock).

## 2. Mandatory suites

### 2.1 Tenant isolation (release gate)
Implemented per MULTITENANCY.md §7: generic reflection-driven test over every `ITenantOwned` entity; endpoint-family IDOR tests (A cannot access B → 404); media endpoint; cache poisoning/host header tests; unresolved context fails closed; guard rejects forged `TenantId`. Runs on every PR (it is fast with a shared container).

### 2.2 Authorization matrix
A data-driven test enumerates the table in SECURITY.md §3 (role × capability) and asserts allow/deny at the **service** layer and at the HTTP/Blazor endpoint layer.

### 2.3 Block system
For each block type: valid props pass; invalid/unknown/oversized props rejected; sanitization applied; upgrader from each previous `schemaVersion`; renderer produces expected HTML (snapshot via Verify with whitespace-normalized HTML); renders in all supported themes without exception; references to missing entities render safely.

### 2.4 Publishing workflow
State-machine tests for `Page`/`PageVersion` (all transitions, illegal ones rejected); concurrency conflict; publish invalidates cache tag; unpublished returns 404; rollback creates draft; version retention.

### 2.5 Forms
Each submission type: schema validation, honeypot/timing/Origin/rate-limit rejection, duplicate guard (course registrations), outbox (email + SMS) written in same transaction, no visitor PII in SMS body, status transitions, disabled form returns 404, spam handling, PII masking in logs.

### 2.6 Domains
Fake `IDnsLookup`: verification success/mismatch/timeouts; lifecycle transitions; primary redirect rules; unverified host never resolves; takeover scenario (tenant B cannot add A's host); resolver cache TTL and invalidation.

### 2.7 SEO/PWA
Sitemap contents per vertical; robots variants; canonical on primary host; JSON-LD validity (parsed + required fields); manifest per tenant (colors/icons from settings); app icons (shape, letter, logo); SW script served with correct headers; offline route works (Playwright, network off).

### 2.8 Localization/RTL
Unit tests for digit/Arabic-letter normalization and Jalali conversion (incl. leap years, month boundaries, Persian week); Playwright RTL screenshot checks of key pages; resx completeness test (no missing keys, no unused keys).

## 3. E2E critical journeys (Playwright)

1. Super Admin creates Bakery tenant → owner logs in, changes temp password → edits Home → publishes → public site (subdomain) shows content.
2. Owner creates category + product with gallery → visible at `/products/{slug}`; archive → 404.
3. Visitor submits cake request → success with reference code → owner sees it in inbox with unread badge → moves through statuses.
4. Cooking tenant: instructor profile, category, course + curriculum, visitor registers → inbox.
5. Draft vs published: edit published page, public unchanged until publish; rollback.
6. Custom domain add → fake DNS verify → active → primary redirect (using test hostnames mapped via host-resolver rules).
7. Tenant A user cannot reach tenant B data via URL manipulation.
8. PWA: per-tenant manifest is valid (offline navigation to `/offline` is checked once F-PWA-03/04 are built, post-MVP).

## 4. Test data

- Builders/fixtures create two tenants (`bakery-a`, `cook-b`) with minimal data; deterministic ids where needed.
- Never use production-like personal data; Persian sample text (placeholder lorem in Persian) used in RTL tests.
- Each integration test class uses a shared container with **per-test transaction rollback or Respawn reset**.

## 5. CI gates (see [DEPLOYMENT.md](DEPLOYMENT.md))

PR: build (warnings as errors) → format check → unit → architecture → integration (incl. isolation) → component tests → vulnerability scan (`dotnet list package --vulnerable --include-transitive`). Nightly: E2E, Lighthouse CI, perf smoke, full migration-from-scratch test, backup/restore smoke on a scratch DB. Release: everything + manual checklist.

## 6. Coverage and quality

No blanket % target; instead: every acceptance criterion in FEATURES.md maps to ≥ 1 automated test (referenced by feature id in test name/trait `[Trait("Feature","F-CNT-07")]`); services' branches covered for business rules; mutation testing optional later. Flaky tests are fixed or removed within a week.

## 7. Manual testing

Pre-launch: security checklist, RTL/mobile device pass (low-end Android, Chrome + Samsung Internet + Firefox), real Iranian ISP connectivity test for Blazor circuits (F-FND-06), print/screen-reader smoke test, backup restore rehearsal.
