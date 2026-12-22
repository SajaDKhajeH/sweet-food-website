# Definition of Done

> A feature (see [FEATURES.md](../07-project-management/FEATURES.md)) is **Done** only when **every applicable item** below is true. The PR description must tick them. "N/A" requires a one-line reason.

## 1. Feature level

- [ ] Implements exactly the acceptance criteria of the feature id (no silent scope additions; extra ideas go to FEATURES.md as new ids).
- [ ] Each acceptance criterion has an automated test tagged `[Trait("Feature","F-XXX-NN")]`.
- [ ] Behaviour matches the owning docs; if a doc was wrong/incomplete it is updated **in the same PR** (and ADR written/superseded for architectural changes).
- [ ] Entity, enum, role, status and project names match [DOMAIN-MODEL.md](../02-architecture/DOMAIN-MODEL.md).

## 2. Code quality

- [ ] Builds with zero warnings (warnings-as-errors); `dotnet format` clean; no unused code/TODOs without feature id.
- [ ] Follows [CODING-STANDARDS.md](CODING-STANDARDS.md); reviewed (human or `/code-review`) and review comments resolved.
- [ ] No new dependency without justification (and ADR if architectural); package licenses verified (OSS/permissive; no revenue-based commercial licenses without approval); no known High/Critical vulnerabilities.
- [ ] Sensitive or doubtful code has a row in [REVIEW-QUEUE.md](../07-project-management/REVIEW-QUEUE.md).
- [ ] Architecture tests pass (module dependency rules, `IgnoreQueryFilters` allow-list).

## 3. Multi-tenancy and security (every feature touching data)

- [ ] New tenant-owned entities implement `ITenantOwned`, have tenant-prefixed indexes/composite FKs, and appear in the isolation suite (automatic) — suite green.
- [ ] No `TenantId` accepted from request/UI; foreign ids return not-found.
- [ ] Authorization enforced in the **service** and covered by matrix tests; roles per SECURITY.md §3.
- [ ] Inputs validated and normalized; outputs encoded; rich text sanitized; uploads validated.
- [ ] No secrets or PII in code/logs; audit log entries added where DOMAIN-MODEL requires.
- [ ] Rate limiting/anti-abuse applied to any new public endpoint.

## 4. Data and migrations

- [ ] Migration included, reviewed, applies on empty DB and on previous version's DB; backward-compatible (expand/contract).
- [ ] Seed data idempotent; indexes justified by queries.

## 5. UX, i18n and accessibility

- [ ] All strings in `.resx` (fa); no hard-coded text; RTL verified at 360 px and desktop; logical CSS only.
- [ ] Dates Jalali, digits per ADR-0007; mobile numbers validated/normalized.
- [ ] Keyboard-accessible, labelled controls, contrast ≥ 4.5:1; loading/empty/error states present.
- [ ] CMS actions show Persian success/failure feedback; destructive actions confirmed.

## 6. Public-site features additionally

- [ ] Page works without JS (except documented enhancements); no third-party/foreign requests (CSP clean).
- [ ] Cacheable and correctly invalidated on change; Lighthouse mobile budgets met on affected pages.
- [ ] SEO: title/description/canonical/OG/structured data correct; sitemap updated.

## 7. Operations

- [ ] Logging added for business events/failures (no PII); health/metrics impacted? updated.
- [ ] Config options documented in [DEPLOYMENT.md](DEPLOYMENT.md) and validated at startup.
- [ ] Works under CI pipeline end to end (build, tests, publish).

## 8. Release-level Done (MVP)

See [MVP-SCOPE.md](../01-product/MVP-SCOPE.md) §5: all MVP features Done, isolation suite green, pre-launch security checklist, restore rehearsal, pilot tenants stable for 2 weeks, Lighthouse targets met, launch-blocking questions answered.
