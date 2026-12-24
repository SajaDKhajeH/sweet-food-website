# Multi-Tenancy

> **Owner of:** how tenant isolation is implemented and verified. Decisions: [ADR-0002](adr/ADR-0002-shared-database-tenant-isolation.md), [ADR-0003](adr/ADR-0003-host-based-tenant-resolution.md), [ADR-0004](adr/ADR-0004-separate-cms-and-public-hosts.md). Schema details: [DATABASE.md](DATABASE.md).

## 1. Model

Shared infrastructure, shared database, shared schema, `TenantId` discriminator. Tenant = `Tenant` row. Central management = Super Admin area. Each tenant has an independent CMS experience (own users, content, media, settings) inside the same CMS application.

## 2. Core abstractions (in `Orak.SharedKernel`)

| Type | Purpose |
|---|---|
| `ITenantOwned` | Marker: entity has `Guid TenantId` (set only by the framework) |
| `IPlatformOwned` | Marker: platform table, no filter |
| `IAppendOnly` | `IPlatformOwned` table that is only ever inserted into (`AuditLog`) |
| `ITenantContext` | `Guid? TenantId`, `bool IsResolved`, `TenantInfo? Tenant`; `IDisposable BeginScope(Guid tenantId)` for jobs/support scope |
| `ITenantContextAccessor` | Scoped, set by middleware / auth / job scope |
| `TenantIsolationException` | Thrown by guard; logged at Error with correlation id; never swallowed |

`OrakDbContext` holds an `ITenantContext` and exposes `CurrentTenantId` for filter expressions (EF evaluates it per query, so the filter is parameterized per context instance).

## 3. Enforcement layers

1. **Read filter (convention):** for each entity type implementing `ITenantOwned`, the model builder adds `HasQueryFilter(e => e.TenantId == CurrentTenantId)`. If `ITenantContext` is not resolved, `CurrentTenantId` = `Guid.Empty` → matches nothing (fail closed).
2. **Write guard (`SaveChangesInterceptor`):**
   - `Added` + `ITenantOwned`: if context unresolved → throw; set `TenantId` (a pre-set different value → throw).
   - `Modified`/`Deleted` + `ITenantOwned`: `TenantId` must equal context, and `TenantId` property must be unmodified.
   - Platform-owned entities may be written only when `ICurrentUser.IsInRole(SuperAdmin)` or inside a `PlatformOperationScope` (provisioning, workers) — otherwise throw.
   - Exception, `IAppendOnly` entities: any caller may insert them (a login, an operator command and a tenant user's action must all be auditable); updating or deleting one always throws, also for SuperAdmin and inside a `PlatformOperationScope`. This covers EF change tracking only, not `ExecuteUpdate`/`ExecuteDelete` or direct SQL ([DATABASE.md](DATABASE.md) §2).
   - `TenantId` is also an EF concurrency token, so it is part of every `UPDATE`/`DELETE` predicate: an attached stub that claims the current tenant affects no row of another tenant.
   - A DI scope serves one tenant at a time: `Set`/`BeginScope` for a different tenant throws. Jobs use a new DI scope per tenant.
3. **Database constraints:** composite FKs `(TenantId, ParentId)` and tenant-prefixed unique indexes (see DATABASE.md).
4. **Storage:** every file path starts with `{TenantId}/`; `IFileStorage` implementations take `tenantId` from `ITenantContext`, never from callers.
5. **Cache keys:** all cache keys/tags include tenant id (`tenant:{id}:…`). The page cache of the public app does this in `PageCachePolicy` ([ARCHITECTURE.md](ARCHITECTURE.md) §5). Every other cache of tenant data is `ITenantCache` ([ADR-0022](adr/ADR-0022-kept-data-in-memory-or-redis.md)), which takes the tenant from `ITenantContext` and reads without keeping when there is none.
6. **Logging:** `TenantId` is a log property; never log other tenants' data.
7. **Authorization:** CMS tenant comes from the user's claim; a user's `TenantId` claim is verified against the `Users.TenantId` DB value whenever the session is checked (every 5 minutes, [SECURITY.md](SECURITY.md) §2) so reassignment/suspension takes effect.

## 4. Permitted exceptions (`IgnoreQueryFilters()` allow-list)

Exactly these call sites may bypass the filter; an architecture test greps for `IgnoreQueryFilters` and fails on any other location:

| Site | Why |
|---|---|
| `DomainResolver` | Resolve host → tenant before context exists (queries platform tables; no tenant-owned data) |
| `PlatformTenantQueries` (Platform module) | Super Admin listings/counters across tenants |
| `OutboxDispatcher` | Worker sends pending emails/SMS of all tenants, then processes each in `BeginScope(tenantId)`. Also removes finished messages of all tenants by age |
| `CacheInvalidationPoller` (Public) and its cleanup job (CMS) | Read/delete `CacheInvalidations` rows across tenants; evictions are always scoped to the row's `tenant:{TenantId}` ([ADR-0014](adr/ADR-0014-cross-app-cache-invalidation.md)) |
| `SubscriptionStatusWorker`, `DomainVerificationWorker` | Platform tables only |
| `AuditLogReader`, `TenantAuditReader` | Read `AuditLog` with explicit predicate; the second always with the tenant of the context |

`MediaCleanup`, `ShopHealthService` (F-PLT-13), `FilmCleanup`, `AutomationDispatcher` and `BookingAddressRefresh` (studio) need no exception: they get the tenant ids from `ITenantDirectory` and open a scope for each.

## 5. Lifecycle of a request

*Public:* host → `DomainResolver` → `TenantInfo` (Id, Slug, Name, Vertical, Status, ThemeId) → `ITenantContextAccessor.Set` → rest of pipeline. Failure → 404/503 before any module code runs.
*CMS:* cookie → claims → `tenant_id` claim → `TenantContextMiddleware` looks the tenant up (`ITenantDirectory`) and calls `ITenantContextAccessor.Set`. There is no context on endpoints open to anonymous users (so a login is never a tenant's), on `/health`, for a claim without a tenant row, or for a `SuperAdmin`, who has no claim.
*CMS Blazor circuit:* a circuit has its own DI scope. `TenantCircuitHandler` hands its authenticated principal to `CircuitSession`, which sets the tenant context and `ICurrentUser` there when the circuit opens, and checks the session on every connection and, once 5 minutes have passed, before processing what the browser sends ([SECURITY.md](SECURITY.md) §2).
*Background job:* explicit `using var _ = tenantContext.BeginScope(id);`.

## 6. Super Admin support access (post-MVP, F-PLT-06)

During the pilot, support is given by phone/screen-share; the design below is kept for when the feature is scheduled.

SuperAdmin may "enter" a tenant's CMS for support: a banner-marked session whose tenant context is set via `BeginScope` to the chosen tenant; writes allowed; every entry/exit and each write action is audited (`AuditLog.Action = "SupportAccess.*"`). No password sharing; no impersonating a specific user.

## 7. Verification (release gate)

The `TenantIsolation` integration suite ([TESTING-STRATEGY.md](../06-development/TESTING-STRATEGY.md)) must pass:
- For **every** `ITenantOwned` entity (found by reflection): create rows for tenants A and B; with context A, queries return only A; context unresolved → empty; updating/deleting a B row by id from context A fails; inserting with explicit B `TenantId` fails.
- For every `IAppendOnly` entity (found by reflection): inserting without role or scope succeeds; updating and deleting fail even for SuperAdmin in platform scope.
- Reflection test: every entity with a `TenantId` property implements `ITenantOwned` or `IPlatformOwned`, or is on the explicit allow-list (`ApplicationUser`, whose `TenantId` is nullable and which is only queried through `Identity` services that apply an explicit tenant predicate); every `ITenantOwned` entity has a tenant-prefixed index.
- HTTP-level tests: for each CMS/Public endpoint family, authenticated tenant A cannot read/modify tenant B resources by guessing ids (expects 404, not 403, to avoid existence leaks).
- Media: tenant A cannot fetch tenant B asset id via `/media/{id}/{variant}` on A's host.
- Cache: after publish on tenant A, tenant B's cached pages are unaffected; host headers cannot poison caches.

## 8. Provisioning a tenant (atomic)

`ITenantProvisioningService.ProvisionAsync(name, slug, vertical, ownerName, ownerMobile)` in one transaction: `Tenant(PendingSetup)` → platform `TenantDomain` (`PlatformSubdomain`, `Active`, primary) → `TenantOwner` user with a one-time temporary password (must change at first login) → `SiteSettings` defaults → starter pages/menus from `IVerticalTemplate` for the vertical → `Subscription(Trialing)` → `AuditLog`. The tenant becomes `Active` when the Super Admin (or later the owner's setup wizard) completes activation. Idempotent on retry via slug uniqueness.

As built by F-PLT-03: the plan is always the seeded `Trial` until F-SUB-01, with a placeholder length of 30 days that nothing acts on (Q-01). Identity creates the owner through `ITenantOwnerCreator` and modules add their default rows through `ITenantDefaults` (so far `SiteSettings`), both interfaces in SharedKernel, so Platform references neither. Starter content comes from the `IVerticalTemplate` of each module the vertical has (so far Shop and Studio); it is told the vertical, so that a shop without fabric gets no text about fabric. A failure at any step, also an exception, leaves nothing behind. The service performs no authorization: the operator CLI calls it directly, the CMS only through `TenantManagement`, which checks `ManagePlatform` (F-PLT-04; an architecture test keeps the services without a check out of the components).

The Super Admin area is the one place where a caller names a tenant: `TenantManagement`, `PlatformTenantQueries` (Platform) and `PlatformUserQueries` (Identity) take a tenant id, check `ManagePlatform` first and touch platform and user tables only. They open a tenant scope just for the audit entry and for provisioning.
