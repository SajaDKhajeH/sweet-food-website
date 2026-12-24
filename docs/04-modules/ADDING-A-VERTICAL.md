# Adding a New Vertical

> **Owner of:** the checklist for adding a business vertical (e.g. `Restaurant`, `Salon`) after Bakery and Cooking Teacher. Rationale: [ADR-0006](../02-architecture/adr/ADR-0006-one-vertical-per-tenant.md). Use [BAKERY.md](BAKERY.md) as the reference implementation. A new vertical is a product decision: do not start one without the product owner's approval and a feature list.

## 1. Before coding (documentation PR)

1. Write `docs/04-modules/{VERTICAL}.md` with the same sections as BAKERY.md: feature mapping, public routes, entities, business rules, request forms + payload schemas, blocks, starter template, SEO/JSON-LD, open questions.
2. Add entities/enums to [DOMAIN-MODEL.md](../02-architecture/DOMAIN-MODEL.md) and tables to [DATABASE.md](../02-architecture/DATABASE.md) (schema named after the vertical; every table tenant-owned with `TenantId`-prefixed indexes).
3. Add plan limit keys if needed to [BUSINESS-MODEL.md](../01-product/BUSINESS-MODEL.md) §2 (and to every existing plan: missing keys fail validation).
4. Add a feature group `F-XXX-NN` to [FEATURES.md](../07-project-management/FEATURES.md) and a phase to [ROADMAP.md](../07-project-management/ROADMAP.md). Reuse the Bakery feature split (categories → items → gallery → public pages → blocks → forms → starter template → structured data).
5. Add new assumptions/questions to the register in [PRODUCT.md](../01-product/PRODUCT.md).

## 2. Implementation checklist (one feature per PR)

| # | Step | Where |
|---|---|---|
| 1 | Add the value to the `Vertical` enum (append only; never renumber) and to the CHECK `CK_Tenants_Vertical` (migration) | `Orak.SharedKernel`, `TenantConfiguration` |
| 2 | Create module project `Orak.Modules.{Vertical}` with the standard folders and `ModuleRegistration.cs` | [ARCHITECTURE.md](../02-architecture/ARCHITECTURE.md) §3 |
| 3 | Add the project to the allowed-references table (same row as Bakery) and to the architecture tests | ARCHITECTURE §3.1, `Orak.ArchitectureTests` |
| 4 | Entities implement `ITenantOwned`; EF configurations; one migration | DATABASE.md |
| 5 | Register in `IVerticalCatalog`: enabled modules, block types, themes, public routes, CMS menu entries | F-PLT-08 |
| 6 | Public routes registered only for this vertical (other verticals get 404) | F-PUB-03 |
| 7 | Block definitions + ViewComponent renderers + CMS editor forms | [BLOCK-SYSTEM.md](../03-design/BLOCK-SYSTEM.md) |
| 8 | Request forms: new `SubmissionType` value(s) + `ISubmissionSchema` implementations; reuse the inbox and workflow ([ADR-0008](../02-architecture/adr/ADR-0008-requests-as-form-submissions.md)) | Forms |
| 9 | `IVerticalTemplate` implementation: starter pages, menus, settings, draft sample content | MULTITENANCY §8 |
| 10 | Theme: start from `orak-base` with token overrides; a dedicated theme only if the product owner asks | [DESIGN-SYSTEM.md](../03-design/DESIGN-SYSTEM.md) |
| 11 | SEO: sitemap entries and JSON-LD builder for the vertical | [SEO-PWA.md](SEO-PWA.md) |
| 12 | Persian strings in the module's `.resx` | ADR-0007 |
| 13 | Tests: isolation suite picks up new entities automatically; add vertical-gating tests (routes, blocks, CMS menu unavailable to other verticals), schema tests, starter-template render test | [TESTING-STRATEGY.md](../06-development/TESTING-STRATEGY.md) |
| 14 | Super Admin "create tenant" form offers the new vertical (`TenantCreate.OtherVerticals`) only when it is finished | CMS-UX §3.1 |

## 3. Rules

- No changes to the Platform, Content, Media or Forms modules should be needed beyond registering new enum values. If one is needed, it is a sign the core is missing an extension point: write an ADR first.
- One vertical per tenant stays (A-03). Changing an existing tenant's vertical is not supported.
- Do not copy Bakery code into a shared "generic catalog" abstraction until a third vertical proves the duplication (avoid premature abstraction, ADR-0012).
- A variant of a vertical that exists (a shop without fabric) is a second enum value with the same module, and a small module for what only one of them has: [ADR-0024](../02-architecture/adr/ADR-0024-shops-with-and-without-fabric.md), and once more for clothing: [ADR-0025](../02-architecture/adr/ADR-0025-clothing-shop.md). Ask for the module (`TenantModules`, `ITenantDirectory`), never for the vertical.
- [STUDIO.md](STUDIO.md) is a complete example from 2026-12-24: module, catalogue entry, CMS pages, public pages, help topics and tests in one place.
