# Domain Management

> **Module:** `Orak.Modules.Platform`. Entities: `TenantDomain` ([DOMAIN-MODEL.md](../02-architecture/DOMAIN-MODEL.md) §3.1). Resolution: [ADR-0003](../02-architecture/adr/ADR-0003-host-based-tenant-resolution.md). TLS: [ADR-0010](../02-architecture/adr/ADR-0010-custom-domain-tls-via-reverse-proxy.md) (Proposed; blocked on Q-05/Q-06). Features: `F-DOM-*`.

## 1. Host types

| Host | `DomainKind` | Created | Notes |
|---|---|---|---|
| `{slug}.{platform-domain}` | `PlatformSubdomain` | Automatically at provisioning (`Active`) | Covered by wildcard cert or per-host cert; cannot be removed; platform domain TBD (Q-07) |
| `www.customer.ir`, `customer.ir` | `Custom` | By `TenantOwner` in CMS (if plan allows: `customDomainAllowed`) | Tenant owns DNS; platform never registers domains (A-09) |
| `cms.{platform-domain}` | – | Reserved | Never a tenant host |

Hostname normalization: trim, lower-case, strip trailing dot and port, IDN → punycode (`xn--`), must be a valid FQDN with ≥ 2 labels, not an IP address, not in the platform domain (except via platform subdomain flow), not already registered (global unique). Persian domains (IDN) are accepted via punycode; display shows Unicode form.

## 2. Custom domain lifecycle

```mermaid
stateDiagram-v2
  [*] --> PendingVerification: owner adds domain
  PendingVerification --> Verified: DNS TXT matches token
  PendingVerification --> Failed: 7 days without verification
  Verified --> ProvisioningCertificate: routing DNS (A/CNAME) points to platform
  ProvisioningCertificate --> Active: certificate issued (auto or manual)
  ProvisioningCertificate --> Failed: issuance fails repeatedly
  Active --> Disabled: owner removes / tenant archived / suspended-for-abuse
  Failed --> PendingVerification: owner retries
  Disabled --> [*]
```

1. **Add:** owner enters hostname → system creates `TenantDomain(PendingVerification)` with random `VerificationToken` (128-bit, base32), shows instructions:
   - TXT record: `_orak-verify.{hostname}` = `orak-verify={token}`
   - Routing record: for subdomains/`www` → `CNAME {tenant-slug}.{platform-domain}` (or a dedicated target host); for apex → `A` record to the platform IPv4 (value from config `PlatformPublicIps`), `AAAA` if configured. (ALIAS/ANAME depends on the tenant's DNS provider.)
2. **Verify:** `DomainVerificationWorker` (every 5 min, back-off after day 1, plus on-demand "Check now" limited to 1/min) resolves the TXT via the system resolver (plus an optional configured public resolver); match → `Verified`. A check also resolves A/CNAME to see if routing points to us → `ProvisioningCertificate`.
3. **Certificate:** automated issuance (ADR-0010) or **manual fallback**: Super Admin installs a certificate and sets `Active`. A host is only served (resolves in `DomainResolver`) when `Active`. While `ProvisioningCertificate`, plain-HTTP requests to the host return a platform notice page (HTTP only; no tenant content).
4. **Primary:** owner picks one `Active` domain as primary; all other active hosts (including the platform subdomain) respond with **301 → primary** (path and query preserved), except `/.well-known/acme-challenge/*`, `/health`, `/internal/*`. Default primary = platform subdomain until a custom domain becomes `Active` and the owner chooses to switch (no automatic switch).
5. **Remove/disable:** owner can remove a custom domain (→ `Disabled`, cache invalidated, hostname freed after 30 days to avoid immediate re-claim by another tenant — configurable). Archiving/suspending a tenant disables custom hosts (suspended → 503 page; archived → resolves nowhere). As built by F-PLT-05 the domain rows stay as they are, because the status of the tenant decides; so the hostname of an archived tenant is not freed yet.
6. **Re-verification:** every 24 h the worker re-checks `Active` domains' TXT; 7 consecutive failures → notify owner; 30 days → set `Failed` (guards against domain transfer/takeover while keeping short outages harmless). Configurable.
7. **Limits:** `maxCustomDomains` (plan). Removing the platform subdomain is impossible.

## 3. Resolution and caching

`IDomainResolver.ResolveAsync(host)` → `TenantInfo?`: in-memory `ConcurrentDictionary`/`IMemoryCache` keyed by host, TTL 60 s, **negative caching 15 s**; invalidated by domain/tenant status changes via a `domains` tag in `CacheInvalidations` ([ADR-0014](../02-architecture/adr/ADR-0014-cross-app-cache-invalidation.md)), so a change made in the CMS reaches the Public app within ~2 s; the 60 s TTL is only a safety net. Only `Active` domains resolve, and only for tenants that are `PendingSetup`, `Active` or `Suspended`; the public app decides by that status what to show (F-PUB-05). An `Archived` tenant resolves nowhere.

As built by F-DOM-01: at most 10,000 hosts are remembered, because anyone can send any host; beyond that each lookup asks the database. `TenantResolutionMiddleware` runs in the public app right after the shared middleware and the security headers. It skips `/health` and the static files shipped with the app, sets the tenant context, and answers a host that leads to no tenant with a generic Persian 404 (`noindex`, F-PUB-01). The `domains` invalidation came with F-PUB-04: a change of the status of a tenant or of its primary domain is followed within seconds. A host that was asked for before it existed is still unknown for up to 15 s.

As built by F-DOM-02: before the cache and the database are asked, `DomainResolver` refuses the platform's own addresses: the platform domain itself, `CmsHost`, every reserved label ([ADR-0003](../02-architecture/adr/ADR-0003-host-based-tenant-resolution.md)) and anything deeper than one label below the platform domain (`www.{slug}.{platform-domain}`). A row in `TenantDomains` cannot change that. A `CmsHost` whose label is not reserved is refused as a slug by provisioning.

## 4. Security rules

- Never resolve a tenant from `X-Forwarded-Host`/`Host` unless the host exists in `TenantDomains` as `Active`.
- Unverified hostnames never serve tenant content or receive certificates.
- Verification token is per-domain, unguessable, never reused; TXT proof must match the **current** token.
- A hostname active for tenant A cannot be added by tenant B (unique) — a "dispute" is a Super Admin manual operation (audited).
- All domain changes write `AuditLog`.
- Cookies are host-only; the public app sets none that affect auth.

## 5. Super Admin tools

**Until these tools exist:** `set-domain --slug <slug> --domain <host>` (F-PLT-09), or the page of the tenant in the Super Admin panel (F-PLT-12), which can also go back to the platform address, makes a custom host `Active` and primary at once. It checks neither ownership nor DNS nor certificate: the operator vouches for them. The previous primary stays active; redirecting it is F-DOM-04. `www` and the bare domain are two hosts, so run it for both, the primary one last. A host below the platform domain is refused with a message of its own (`platform.domain.on_platform`): a tenant has only the one of its slug. That can be changed on the same page until the tenant is activated (F-PLT-16); its host changes with it, and the old one is free again.

Domain list across tenants (status, last check, failure reason), force re-check, manual state set (with reason, audited) for the manual-certificate fallback, release hostname.

## 6. Local development

`{slug}.orak.localhost` resolves to loopback natively in modern browsers; `create-tenant` makes one (DEPLOYMENT §4); there is no seeder of sample tenants. `localhost` itself is not a tenant's address and answers 404. Custom-domain flow is testable via a fake DNS resolver (`IDnsLookup`) in tests.

## 7. Open points

Platform domain and IPs (Q-07), TLS automation (Q-06), hosting/proxy (Q-05), `.ir` domain DNS behaviour with Let's Encrypt validation from Iranian networks (risk R-03).
