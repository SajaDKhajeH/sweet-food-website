# ADR-0004: CMS and Public Sites Run as Separate Applications on Separate Hosts

- Status: Accepted
- Date: 2026-12-12

## Context
Tenant public sites run on arbitrary custom domains. If the CMS (with Identity cookies) shared those hosts, a tenant-authored content bug (XSS) could reach authenticated sessions, and cookies would need to span many domains.

## Decision
- `Orak.Web.Cms` is served **only** from the platform CMS host: `cms.{platform-domain}`. Super Admin lives in the same app under `/platform` (role `SuperAdmin` only).
- `Orak.Web.Public` is served from tenant hosts and **never** issues or reads Identity cookies. It has no login UI.
- The CMS host is excluded from tenant resolution (reserved label `cms`).
- Both apps use the same database and a **shared ASP.NET Core Data Protection key ring persisted in SQL Server** (`PersistKeysToDbContext`) so the CMS can issue short-lived signed **preview tokens** that the Public app validates (see [BLOCK-SYSTEM.md](../../03-design/BLOCK-SYSTEM.md) §Preview).
- Cookies: `__Host-` prefix, `Secure`, `HttpOnly`, `SameSite=Lax`, scoped to the CMS host.
- Public-site responses never contain user-controllable inline script; tenant content is sanitized HTML/blocks only (see [SECURITY.md](../SECURITY.md)).

## Consequences
- (+) Strong isolation of authenticated surface from tenant-authored content.
- (+) Public app can be scaled/cached/restarted independently of the CMS.
- (−) Two deployments to operate; mitigated by identical pipeline and shared module code.
- (−) Preview requires cross-app signed tokens.
