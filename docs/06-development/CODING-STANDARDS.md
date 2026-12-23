# Coding Standards

> Applies to all C#/Razor/Blazor/CSS/JS in this repo. Architecture rules: [ARCHITECTURE.md](../02-architecture/ARCHITECTURE.md). Decisions: [ADR-0012](../02-architecture/adr/ADR-0012-plain-application-services.md). Quality gate: [DEFINITION-OF-DONE.md](DEFINITION-OF-DONE.md).

## 1. General

- C# 14 / .NET 10; `Nullable` enabled, `TreatWarningsAsErrors` true (with a documented, minimal `NoWarn` list), `ImplicitUsings` enabled, file-scoped namespaces, `LangVersion` default.
- Central package management (`Directory.Packages.props`), shared `Directory.Build.props` (analyzers, nullable, warnings-as-errors, deterministic builds), `.editorconfig` enforced in CI (`dotnet format --verify-no-changes`).
- Namespaces mirror folders: `Orak.Modules.Bakery.Services`. One public type per file, file named after the type.
- Naming: `PascalCase` types/members, `_camelCase` private fields, `I` prefix interfaces, `Async` suffix for async methods, enums singular. Domain terms **must match** [DOMAIN-MODEL.md](../02-architecture/DOMAIN-MODEL.md) exactly (`TenantOwner`, `FormSubmission`, `PageVersion`, …). Do not invent synonyms.
- Prefer `record` for DTOs/value objects, `sealed` classes by default, `required` properties, collection expressions, primary constructors for simple DI services.
- No `#region`, no commented-out code, no `TODO` without an issue/feature id (`// TODO(F-CNT-07): …`).
- Public API of modules is intentionally small: mark everything `internal` unless used by another project; use `InternalsVisibleTo` for tests only.

## 2. Layering and dependencies

- Follow the reference matrix in ARCHITECTURE.md §3.1; violating it fails `Orak.ArchitectureTests`.
- Web projects contain **no business rules**: Razor Pages/Blazor components call services and render. Mapping to view models is explicit.
- Services use `OrakDbContext` directly; no generic repositories, no MediatR, no AutoMapper, no Unit-of-Work wrapper.
- Services are scoped, registered in each module's `AddXxxModule`. Interfaces only when consumed across modules or to enable test doubles of external systems (email, SMS, DNS, clock, file storage, payment).
- Never construct `DbContext` manually; never call `SaveChanges` from UI code — the service method owns the transaction boundary.

## 3. Tenancy rules (non-negotiable)

1. Never accept `TenantId` as a parameter from callers/UI/requests. Obtain it from `ITenantContext` (set by the framework).
2. Never set `TenantId` on an entity in code — the interceptor stamps it.
3. Never use `IgnoreQueryFilters()` outside the allow-list in [MULTITENANCY.md](../02-architecture/MULTITENANCY.md) §4.
4. New tenant-owned entity = implements `ITenantOwned` + tenant-prefixed indexes + composite FKs + added to isolation tests (automatic via reflection) + migration review.
5. Cache keys, file paths, log scopes include the tenant.
6. A not-found *and* a belongs-to-another-tenant resource are indistinguishable (return not found).

## 4. Error handling

- Expected failures (validation, not found, conflict, limit exceeded, forbidden) → `Result`/`Result<T>` with `Error(Code, MessageKey, Details?)`. Error codes are stable strings `module.area.reason` (e.g. `content.page.slug_taken`) with a resx message each.
- Exceptions only for programmer errors/infrastructure failures; they bubble to the global handler (logged with correlation id, Persian generic message to user). Never catch `Exception` to hide failures; never swallow `TenantIsolationException`.
- Validate at the service boundary; entities guard their invariants in state-transition methods (`FormSubmission.MarkContacted()`), returning `Result`.
- Concurrency conflicts (`DbUpdateConcurrencyException`) are translated to `*.conflict` errors.

## 5. Data access

- `AsNoTracking()` for reads; project to DTOs (`Select`) on public read paths.
- No lazy loading; `Include` explicitly; avoid cartesian explosions (`AsSplitQuery` when needed).
- All queries ordered deterministically before paging. Page size ≤ 100.
- Migrations per [DATABASE.md](../02-architecture/DATABASE.md) §3. Enum numeric values are append-only.
- `DateTime`: always `DateTimeOffset`/UTC via injected `TimeProvider`.

## 6. Async and performance

- Async all the way; pass `CancellationToken` through service methods (`ct` last parameter). No `.Result`/`.Wait()`.
- No N+1 in render paths (block loaders batch). Large lists paged.
- Keep tenant data only with `ITenantCache`, and only what every visitor may see ([ARCHITECTURE.md](../02-architecture/ARCHITECTURE.md) §5). `IMemoryCache` is for counters and codes of the process.
- A number or a list for the staff must not read every order of the shop. Conditions joined by "or" over several tables, and a sort by a computed value, make SQL Server do that: join short lists of ids (`OrderService.NeedingAction`), or read two sorted lists after each other. Read only the columns that are used.

## 7. Blazor (CMS)

- Components small and focused; page components in `Pages/`, reusable in `Shared/`; code-behind (`.razor.cs`) once logic exceeds ~30 lines.
- Every routable component has `[Authorize(Policy=…)]`, except the account pages named in SECURITY §3; services re-authorize.
- No business logic or EF in components — call services. Dispose subscriptions/JS references (`IAsyncDisposable`).
- UI strings from `IStringLocalizer` (resx); no literals. Use `MudBlazor` components consistently; no raw CSS frameworks.
- Avoid large state in circuits; reload from services. A circuit keeps one `OrakDbContext` for its whole life, so a service method that loads an entity to change it calls `db.ChangeTracker.Clear()` first; otherwise it gets back the row it read earlier, or the leftovers of a failed save.
- Forms use `EditForm` + DataAnnotations + server validation messages.

## 8. Razor Pages (public)

- SSR, no client-side framework. View components per block. Tag helpers/partials for repeated markup.
- Every output is encoded by default; `Html.Raw` only through `SafeHtml` on sanitized content.
- Pages are cache-friendly: no per-user content, no antiforgery tokens inside cached HTML ([SECURITY.md](../02-architecture/SECURITY.md) §4).
- CSS: logical properties only, BEM-ish class names (`block__element--modifier`), no `!important`, no inline `style`/`<script>` (CSP). JS: vanilla ES modules, progressive enhancement, no jQuery.

## 9. Localization

All user-visible strings in `.resx` (`fa` default). Keys: `Area.Context.Meaning` (e.g. `Bakery.Product.NameLabel`). Dates/numbers through `IDateFormatter`/`FaDigits`. Never concatenate translated fragments.

## 10. Logging

Serilog structured templates (`"Published page {PageId}"`), no string interpolation in templates. No PII (mask mobile numbers), no secrets, no whole entities/payloads. Levels: Debug (dev only), Information (business events), Warning (recoverable anomalies, security events), Error (failures), Critical (data-integrity/isolation breaches).

## 11. Testing expectations

Per [TESTING-STRATEGY.md](TESTING-STRATEGY.md): test names `Method_Scenario_Expected`; Arrange-Act-Assert; no logic in tests; integration tests use real SQL Server.

## 12. Git and PRs

- Trunk-based with short-lived branches `feat/F-CNT-07-page-editor`, `fix/…`, `chore/…`; PR per feature id (or smaller). Conventional Commits (`feat(content): …`).
- PR template checklist = [DEFINITION-OF-DONE.md](DEFINITION-OF-DONE.md). Squash merge. No force-push to `main`.
- Never commit secrets, `.env`, user-secrets, local DBs, or uploaded media.

## 13. Documentation upkeep

Changing behaviour covered by docs requires updating the owning doc **in the same PR**. New architectural decisions → new ADR (`ADR-00NN`, never edit an accepted ADR; supersede it). The owning-doc map is in [AGENTS.md](../../AGENTS.md).
