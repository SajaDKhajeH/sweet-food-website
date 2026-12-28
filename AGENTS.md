# AGENTS.md — Instructions for AI Coding Agents

This repository builds **ORAK Web Platform**: a multi-tenant SaaS for professional websites (first verticals: **Bakery**, **Cooking Teacher**) for the Iranian market. **The documentation in `docs/` is the single source of truth.** Read the relevant docs before changing anything; update them in the same change when behaviour changes.

## Current status

**Implementation started 2026-12-12** (product owner asked to begin). The Shop and Studio verticals, the CMS and the platform panel are built and run on a test host; production is installed for the fabric shop since 2026-12-27, not open for sales yet ([DEPLOYMENT §13](docs/06-development/DEPLOYMENT.md#13-production-on-the-windows-host)). See [ROADMAP, Progress](docs/07-project-management/ROADMAP.md#progress). Continue **one feature id at a time** ([FEATURES.md](docs/07-project-management/FEATURES.md)).

## Read order for a new session

1. This file → 2. [PRODUCT.md](docs/01-product/PRODUCT.md) (vision, assumptions A-xx, open questions Q-xx) → 3. [ARCHITECTURE.md](docs/02-architecture/ARCHITECTURE.md) → 4. [DOMAIN-MODEL.md](docs/02-architecture/DOMAIN-MODEL.md) → 5. the docs for your feature (map below) → 6. the feature's row in FEATURES.md.

## Owning-document map (each topic has exactly one owner; link, don't copy)

| Topic | Owner |
|---|---|
| Vision, personas, assumptions & open questions | [docs/01-product/PRODUCT.md](docs/01-product/PRODUCT.md) |
| MVP in/out of scope | [MVP-SCOPE.md](docs/01-product/MVP-SCOPE.md) |
| Market implications | [TARGET-MARKET.md](docs/01-product/TARGET-MARKET.md) |
| Plans, limits, subscription lifecycle | [BUSINESS-MODEL.md](docs/01-product/BUSINESS-MODEL.md) |
| Solution layout, module rules, pipelines | [ARCHITECTURE.md](docs/02-architecture/ARCHITECTURE.md) |
| Entity/enum/role/status names & business rules | [DOMAIN-MODEL.md](docs/02-architecture/DOMAIN-MODEL.md) |
| Tables, indexes, migrations | [DATABASE.md](docs/02-architecture/DATABASE.md) |
| Tenant isolation | [MULTITENANCY.md](docs/02-architecture/MULTITENANCY.md) |
| Auth, authorization matrix, security controls | [SECURITY.md](docs/02-architecture/SECURITY.md) |
| Security holes that were found, fixed or accepted | [SECURITY-REVIEW.md](docs/02-architecture/SECURITY-REVIEW.md) |
| Architectural decisions (immutable once accepted) | [docs/02-architecture/adr/](docs/02-architecture/adr/) (ADR-0001…0030) |
| Tokens, themes, a11y, RTL | [DESIGN-SYSTEM.md](docs/03-design/DESIGN-SYSTEM.md) |
| Choosing a length: tape measure and "how much do I need?" | [METRE-PICKER.md](docs/03-design/METRE-PICKER.md) |
| Look of the discounts on the site and in the panel | [DISCOUNTS.md](docs/03-design/DISCOUNTS.md) |
| Favourites: heart, page, messages | [FAVORITES.md](docs/03-design/FAVORITES.md) |
| Look of the reviews on the site and in the panel | [REVIEWS.md](docs/03-design/REVIEWS.md) |
| CMS screens & flows | [CMS-UX.md](docs/03-design/CMS-UX.md) |
| Blocks, publishing, preview | [BLOCK-SYSTEM.md](docs/03-design/BLOCK-SYSTEM.md) |
| Bakery module | [BAKERY.md](docs/04-modules/BAKERY.md) |
| Cooking Teacher module | [COOKING-TEACHER.md](docs/04-modules/COOKING-TEACHER.md) |
| Shop module (catalogue, orders, payment) | [SHOP.md](docs/04-modules/SHOP.md) |
| Studio module (portfolio, requests, films by private link) | [STUDIO.md](docs/04-modules/STUDIO.md) |
| Adding a new vertical | [ADDING-A-VERTICAL.md](docs/04-modules/ADDING-A-VERTICAL.md) |
| Domains & TLS | [DOMAIN-MANAGEMENT.md](docs/04-modules/DOMAIN-MANAGEMENT.md) |
| SEO & PWA | [SEO-PWA.md](docs/04-modules/SEO-PWA.md) |
| Code style & patterns | [CODING-STANDARDS.md](docs/06-development/CODING-STANDARDS.md) |
| Testing | [TESTING-STRATEGY.md](docs/06-development/TESTING-STRATEGY.md) |
| Deploy/ops/backups/monitoring | [DEPLOYMENT.md](docs/06-development/DEPLOYMENT.md) |
| Overview for people, in Persian: architecture, implementation, migrations, releases (a summary; the owners win) | [PROJECT-GUIDE.fa.md](docs/PROJECT-GUIDE.fa.md) |
| Done checklist | [DEFINITION-OF-DONE.md](docs/06-development/DEFINITION-OF-DONE.md) |
| Feature IDs & acceptance criteria | [FEATURES.md](docs/07-project-management/FEATURES.md) |
| Phases, risks | [ROADMAP.md](docs/07-project-management/ROADMAP.md) |
| Sensitive code that waits for a careful review | [REVIEW-QUEUE.md](docs/07-project-management/REVIEW-QUEUE.md) |
| Design problems of the CMS and the state of their fixes | [CMS-UX-REVIEW.md](docs/07-project-management/CMS-UX-REVIEW.md) |
| Features and reports proposed for the CMS, their priority and state | [CMS-PRODUCT-REVIEW.md](docs/07-project-management/CMS-PRODUCT-REVIEW.md) |
| Kinds and rules of the discounts, and the choices behind them | [DISCOUNT-PRODUCT-PLAN.md](docs/07-project-management/DISCOUNT-PRODUCT-PLAN.md) |
| Who may review a product, rules and the choices behind them | [PRODUCT-REVIEWS-PLAN.md](docs/07-project-management/PRODUCT-REVIEWS-PLAN.md) |
| Help inside the CMS: topics, how they are written, order of building | [PANEL-HELP-PLAN.md](docs/07-project-management/PANEL-HELP-PLAN.md) |
| Problems of and features proposed for the buyer's account, their priority and state | [ACCOUNT-PRODUCT-REVIEW.md](docs/07-project-management/ACCOUNT-PRODUCT-REVIEW.md) |
| Favourites of the visitors of a shop: rules, choices, what may come later | [FAVORITES-PRODUCT-PLAN.md](docs/07-project-management/FAVORITES-PRODUCT-PLAN.md) |
| Following the sewing of a garment: design for buyer and staff, choices | [SEWING-PROGRESS-PLAN.md](docs/07-project-management/SEWING-PROGRESS-PLAN.md) |
| Design of those changes to the buyer's account | [ACCOUNT-UX-PLAN.md](docs/07-project-management/ACCOUNT-UX-PLAN.md) |

(There is intentionally no `docs/05-*` folder.)

## Hard rules (never violate)

1. **Tenant isolation first.** Never accept `TenantId` from callers/UI/requests; never set it manually; never use `IgnoreQueryFilters()` outside the allow-list; a foreign resource is "not found". See MULTITENANCY.md and CODING-STANDARDS §3.
2. **Use canonical names** from DOMAIN-MODEL.md exactly (`Vertical`, `TenantOwner`, `FormSubmission`, `PageVersion`, `SubmissionStatus`, …). Do not invent synonyms or alternative statuses.
3. **Do not invent business requirements.** If information is missing, check the assumptions/open-questions register in PRODUCT.md. If a feature is blocked by a Q-xx, **stop and ask the product owner**; do not silently pick a default (documented defaults exist only where stated).
4. **E-commerce exists only in the three shop verticals**, `FabricShop`, `GeneralShop` and `ClothingShop` (ADR-0015, ADR-0024, ADR-0025, [SHOP.md](docs/04-modules/SHOP.md)). What concerns fabric belongs to `VerticalModule.Fabric` and must not appear in the others; what concerns sizes belongs to `VerticalModule.Clothing`. In every other vertical requests (cake, order, course registration) are `FormSubmission`s with a status workflow, with no cart, checkout, payment, stock or price math, and prices are informational text (ADR-0008).
5. **No foreign runtime dependencies** on public pages or CMS (fonts, CDNs, reCAPTCHA, Google anything). Self-host assets (SECURITY §7).
6. **Persian/RTL first**: strings in `.resx`, logical CSS properties, Jalali dates, digit normalization (ADR-0007).
7. **Keep it simple**: plain services + EF Core directly; no MediatR/AutoMapper/generic repositories/FluentValidation/Hangfire without a new ADR (ADR-0012). No speculative abstractions.
8. **Module boundaries** per ARCHITECTURE §3.1 — enforced by architecture tests.
9. **CMS and public sites are separate apps/hosts** (ADR-0004); the public app never handles CMS or Identity cookies. Its only sign-in is the one of a shop's buyers (ADR-0019).
10. **Security by default**: validate/normalize input, sanitize rich text, encode output, authorize in services, rate-limit public endpoints, never log PII/secrets.
11. **Secrets are never committed.**
12. **Architectural changes need an ADR** (new file `ADR-00NN-*.md`; never edit accepted ADRs — supersede). Update the owning doc in the same PR.

## Working procedure per task

1. Identify the feature id (or create one in FEATURES.md first if truly new, and tell the owner).
2. Read its owning docs and dependencies; confirm dependencies are done.
3. Write tests for each acceptance criterion (tag `[Trait("Feature","F-XXX-NN")]`), implement, run the full relevant suites (isolation + architecture always).
4. Walk the [Definition of Done](docs/06-development/DEFINITION-OF-DONE.md).
5. Update docs touched; keep terminology consistent; small PR (Conventional Commits).
6. Keep the [review queue](docs/07-project-management/REVIEW-QUEUE.md) up to date in the same change: add or reopen a row when you touch money, stock, sign-in or permissions, tenant isolation, uploads, secrets or personal data, a migration of existing data, or background work, and for anything you were unsure about.
7. Report: what changed, tests run and results, anything blocked or assumed.

## Solution conventions

Solution `OrakWebPlatform.sln`, root namespace `Orak`; projects: `Orak.SharedKernel`, `Orak.Persistence`, `Orak.Modules.{Platform|Identity|Content|Media|Forms|Bakery|CookingTeacher|Shop|Studio}`, `Orak.Web.Public` (Razor Pages), `Orak.Web.Cms` (Blazor Web App, InteractiveServer), tests under `tests/Orak.{Unit|Integration|Architecture|Component|E2E}Tests`. SQL Server; EF Core 10; migrations in `Orak.Persistence`; Guid v7 keys; UTC times via `TimeProvider`.

## Commands (verified)

```bash
dotnet tool restore                      # local dotnet-ef
dotnet restore OrakWebPlatform.sln
dotnet build OrakWebPlatform.sln -warnaserror
dotnet test --solution OrakWebPlatform.sln                     # integration tests need Docker running
dotnet test --project tests/Orak.ArchitectureTests             # a single suite
dotnet format OrakWebPlatform.sln --verify-no-changes
dotnet list OrakWebPlatform.sln package --vulnerable --include-transitive
dotnet ef migrations add <Name> -p src/Orak.Persistence -s src/Orak.Web.Cms
dotnet ef database update -p src/Orak.Persistence -s src/Orak.Web.Cms   # development only
dotnet run --project src/Orak.Web.Cms -- seed                  # reference data; idempotent
dotnet run --project src/Orak.Web.Cms -- create-superadmin --mobile <mobile> --name <name>   # password: prompt, or one line on stdin
dotnet run --project src/Orak.Web.Cms -- create-tenant --name <name> --slug <slug> --vertical <Bakery|CookingTeacher|FabricShop|GeneralShop|ClothingShop|Studio> --owner-name <name> --owner-mobile <mobile>   # prints a temporary password once
```

Do not guess other commands; add verified ones here.
