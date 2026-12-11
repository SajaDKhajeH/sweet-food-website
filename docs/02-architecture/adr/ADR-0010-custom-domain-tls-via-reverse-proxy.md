# ADR-0010: Custom Domain TLS via Reverse Proxy with On-Demand ACME

- Status: Proposed (blocked on Q-05 / Q-06: hosting environment unknown)
- Date: 2026-12-12

## Context
Tenants bring their own domains (A-10). Each needs a valid TLS certificate, issued and renewed automatically.

## Decision (recommended)
- Terminate TLS at a reverse proxy in front of `Orak.Web.Public` that supports **on-demand ACME** (Caddy recommended). Before issuing a certificate for an unknown hostname, the proxy calls an internal "ask" endpoint on the Public app (`GET /internal/tls-allowed?domain=…`) which returns 200 only if the host is a `TenantDomain` in a state that permits issuance (`Verified` or later). This prevents certificate abuse.
- The platform wildcard `*.{platform-domain}` certificate is obtained via DNS-01 (needs DNS provider API) or individual certs per subdomain.
- The app itself speaks plain HTTP to the proxy on a private interface; `ForwardedHeaders` trust is restricted to the proxy ([ADR-0003](ADR-0003-host-based-tenant-resolution.md)).
- Domain lifecycle and DNS instructions: [DOMAIN-MANAGEMENT.md](../../04-modules/DOMAIN-MANAGEMENT.md).

## Fallback
If the hosting environment forbids a custom proxy (e.g. plain IIS shared hosting), custom domains are provisioned **manually** by the platform operator (Super Admin marks `ProvisioningCertificate → Active` after installing the certificate). The data model and UI are identical; only automation differs.

## Consequences
- Final choice must be confirmed once hosting is known. Until then F-DOM-05 (automatic TLS) is marked **blocked**; F-DOM-01..04 proceed.
- Let's Encrypt reachability/rate limits from Iranian hosting must be validated early (risk R-03 in [ROADMAP.md](../../07-project-management/ROADMAP.md)).
