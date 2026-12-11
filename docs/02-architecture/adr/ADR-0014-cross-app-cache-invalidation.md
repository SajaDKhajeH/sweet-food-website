# ADR-0014: Cross-App Cache Invalidation via a Database Invalidation Log

- Status: Accepted
- Date: 2026-12-12

## Context
CMS and Public are separate processes ([ADR-0004](ADR-0004-separate-cms-and-public-hosts.md)). Publishing, entity edits, settings/theme changes and domain changes happen in the **CMS** process, but the output cache, sitemap cache, manifest cache and domain-resolution cache live **in the Public process's memory** (A-11). The CMS cannot evict them directly. The first draft was inconsistent (ARCHITECTURE: "evicted by tag on publish, TTL 10 min"; FEATURES F-PUB-04: "TTL ≤ 60 s"), and a 10-minute stale site after "Publish" is not acceptable to users.

## Decision
- New tenant-owned table `CacheInvalidations` (`Id` bigint identity, `TenantId`, `Tag`, `CreatedAt`). Any CMS service that changes publicly visible data calls `ICacheInvalidationPublisher.Publish(tag)`, which adds a row **in the same transaction** as the change (tags: `tenant:{id}`, `page:{id}`, `sitemap`, `manifest`, `domains`).
- A hosted service in the Public app, `CacheInvalidationPoller`, every **2 seconds** reads rows with `Id > lastSeenId` (cross-tenant read, on the `IgnoreQueryFilters` allow-list in [MULTITENANCY.md](../MULTITENANCY.md) §4), evicts the matching output-cache tags (always scoped to `tenant:{TenantId}`) and in-memory caches, and advances `lastSeenId`. On startup it sets `lastSeenId = MAX(Id)` (fresh process has empty caches).
- Rows older than 24 h are deleted by a daily cleanup in the CMS app.
- Safety-net TTLs stay: output cache 10 min, domain resolver 60 s (positive) / 15 s (negative). In-process invalidation inside the same app still happens immediately.
- Rejected: an HTTP "evict" endpoint on the Public app (fails silently if Public is restarting, and needs a second auth mechanism); Redis/distributed cache (extra infrastructure, against A-11).

## Consequences
- (+) Changes are visible on the public site within ~2 s; transactional (no invalidation without a commit, no commit without invalidation).
- (+) Works unchanged if the two apps later run on different hosts; with multiple Public instances each instance polls independently.
- (−) One tiny indexed query every 2 s; acceptable.
