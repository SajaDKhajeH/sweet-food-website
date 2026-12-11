# ADR-0002: Shared Database, Shared Schema, `TenantId` Column

- Status: Accepted
- Date: 2026-12-12

## Context
Strict tenant data isolation is mandatory. Hosting is shared and cost-sensitive; hundreds of small tenants (bakeries, teachers) are expected, each with tiny data volumes. Database-per-tenant would multiply operations (migrations, backups, connections) for no benefit at this size.

## Decision
One SQL Server database. Every tenant-owned table has a non-null `TenantId uniqueidentifier` column. Isolation is enforced in **three layers**:

1. **EF Core global query filter** on every entity implementing `ITenantOwned`: `e.TenantId == currentTenant.TenantId`. Registered by convention in `OrakDbContext.OnModelCreating`, never by hand per entity.
2. **SaveChanges guard**: on insert, `TenantId` is stamped from `ITenantContext`; on insert/update/delete, any entity whose `TenantId` differs from the current tenant throws `TenantIsolationException`. Code can never set `TenantId` manually.
3. **Tests**: an architecture/reflection test fails the build if an entity with a `TenantId` property implements neither `ITenantOwned` nor `IPlatformOwned` (sole allow-listed exception: `ApplicationUser`), and integration tests prove cross-tenant reads/writes fail.

Additional rules:
- `ITenantContext` has no tenant → tenant-owned queries return **nothing** and writes throw (fail closed).
- `IgnoreQueryFilters()` is forbidden outside `Orak.Modules.Platform` and the tenant-resolution service; enforced by an analyzer-style architecture test (grep-based) and code review.
- All indexes on tenant-owned tables start with `TenantId`. Unique constraints are tenant-scoped (e.g. unique `(TenantId, Slug)`).
- Platform-owned tables (`Tenant`, `Plan`, `TenantDomain`, `Subscription`) are **not** tenant-filtered; they are only reachable through Platform module services restricted to the Super Admin area and the host-resolution service.
- File storage is partitioned by `TenantId` as well (see [ADR-0009](ADR-0009-media-storage-behind-abstraction.md)).

Full detail: [MULTITENANCY.md](../MULTITENANCY.md).

## Consequences
- (+) One migration path, one backup, cheap per-tenant cost.
- (+) Three independent safety nets.
- (−) A bug in the filter infrastructure affects all tenants → mandatory isolation test suite is a release gate ([TESTING-STRATEGY.md](../../06-development/TESTING-STRATEGY.md)).
- (−) No per-tenant restore from a database backup without tooling (tenant export/restore is a post-MVP feature; see Q-19).
- Row-level security in SQL Server is **not** adopted for MVP (complexity vs. benefit); revisit if compliance requires it.
