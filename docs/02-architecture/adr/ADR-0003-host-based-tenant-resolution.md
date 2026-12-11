# ADR-0003: Tenant Resolution by Host Header (Public) and by Claim (CMS)

- Status: Accepted
- Date: 2026-12-12

## Context
Tenants are reached through a platform subdomain (`{slug}.{platform-domain}`, see Q-07) or a custom domain. The CMS is used by authenticated users who belong to exactly one tenant (A-05).

## Decision
**Public site (`Orak.Web.Public`)**
- Middleware `TenantResolutionMiddleware` runs first. It normalizes the `Host` (lowercase, strip port, IDN → punycode), looks it up in `TenantDomain` via `IDomainResolver` (in-memory cache, ~60 s TTL, explicit invalidation on domain/tenant change), and sets `ITenantContext`.
- Only `TenantDomain.Status = Active` hosts resolve. A `Custom` domain marked `IsPrimary = false` issues a 301 to the primary domain.
- Unknown host → 404 generic page (no information leak). `Suspended`/`Archived` tenant → static "unavailable" page with HTTP 503/410 respectively; behavior for expired subscriptions is pending Q-02.
- The `Host` header is the only tenant input. `X-Forwarded-Host` is honoured **only** when the request comes from the configured trusted reverse proxy (`ForwardedHeaders` with `KnownProxies`).
- Reserved platform labels that cannot be tenant slugs: `www`, `cms`, `admin`, `api`, `app`, `static`, `media`, `cdn`, `mail`, `ftp`, `status`, `docs`, `help`, `support`, `orak`.

**CMS (`Orak.Web.Cms`)**
- Tenant comes from the `tenant_id` claim of the authenticated user, **never** from the URL, host, form field or header. `SuperAdmin` has no tenant claim and may act on a tenant only through an explicit, audited "impersonation/switch" (`ITenantContext.BeginScope(tenantId)` inside the Platform area); every such action is written to `AuditLog`.

**Background jobs** carry `TenantId` explicitly and create a scope via `ITenantContext.BeginScope`.

## Consequences
- (+) Simple, no tenant ID in URLs, custom domains are first-class.
- (+) CMS cannot be tricked into cross-tenant access through request data.
- (−) Resolution cache must be invalidated correctly; covered by tests (F-DOM-xx).
