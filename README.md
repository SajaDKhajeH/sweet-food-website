# ORAK Web Platform

A multi-tenant SaaS platform for creating and managing professional, SEO-friendly, installable (PWA) websites through a central CMS. Target market: **Iran** (Persian, RTL, Jalali). The first vertical that is built is the **Shop** (with online payment, for fabric or for other goods); **Bakery** and **Cooking Teacher** follow.

> **Status:** the Shop vertical, the CMS and the platform panel work on a test host; production is installed for the first shop since 2026-12-27, not open for sales yet. See [Roadmap progress](docs/07-project-management/ROADMAP.md#progress).

## Stack

ASP.NET Core / .NET 10 LTS · Modular Monolith · Razor Pages SSR (public sites) · Blazor Web App (CMS) · SQL Server · EF Core · ASP.NET Core Identity · block-based page builder · PWA · subscription-based · e-commerce only in the Shop vertical (ADR-0015).

## Documentation

Start with [AGENTS.md](AGENTS.md) (rules and the owning-document map). In Persian, for people: [راهنمای کامل پروژه](docs/PROJECT-GUIDE.fa.md) (architecture, implementation, migrations and releases in one place).

| Area | Documents |
|---|---|
| Product | [PRODUCT](docs/01-product/PRODUCT.md) (incl. assumptions & open questions) · [MVP-SCOPE](docs/01-product/MVP-SCOPE.md) · [TARGET-MARKET](docs/01-product/TARGET-MARKET.md) · [BUSINESS-MODEL](docs/01-product/BUSINESS-MODEL.md) |
| Architecture | [ARCHITECTURE](docs/02-architecture/ARCHITECTURE.md) · [DOMAIN-MODEL](docs/02-architecture/DOMAIN-MODEL.md) · [DATABASE](docs/02-architecture/DATABASE.md) · [MULTITENANCY](docs/02-architecture/MULTITENANCY.md) · [SECURITY](docs/02-architecture/SECURITY.md) · [ADRs](docs/02-architecture/adr/) |
| Design | [DESIGN-SYSTEM](docs/03-design/DESIGN-SYSTEM.md) · [CMS-UX](docs/03-design/CMS-UX.md) · [BLOCK-SYSTEM](docs/03-design/BLOCK-SYSTEM.md) |
| Modules | [BAKERY](docs/04-modules/BAKERY.md) · [COOKING-TEACHER](docs/04-modules/COOKING-TEACHER.md) · [SHOP](docs/04-modules/SHOP.md) · [ADDING-A-VERTICAL](docs/04-modules/ADDING-A-VERTICAL.md) · [DOMAIN-MANAGEMENT](docs/04-modules/DOMAIN-MANAGEMENT.md) · [SEO-PWA](docs/04-modules/SEO-PWA.md) |
| Development | [CODING-STANDARDS](docs/06-development/CODING-STANDARDS.md) · [TESTING-STRATEGY](docs/06-development/TESTING-STRATEGY.md) · [DEPLOYMENT](docs/06-development/DEPLOYMENT.md) · [DEFINITION-OF-DONE](docs/06-development/DEFINITION-OF-DONE.md) |
| Project management | [ROADMAP](docs/07-project-management/ROADMAP.md) · [FEATURES](docs/07-project-management/FEATURES.md) |

## ADR index

| ADR | Decision |
|---|---|
| [0001](docs/02-architecture/adr/ADR-0001-modular-monolith.md) | Modular monolith, two deployables |
| [0002](docs/02-architecture/adr/ADR-0002-shared-database-tenant-isolation.md) | Shared DB, `TenantId`, three-layer isolation |
| [0003](docs/02-architecture/adr/ADR-0003-host-based-tenant-resolution.md) | Tenant by Host (public) / claim (CMS) |
| [0004](docs/02-architecture/adr/ADR-0004-separate-cms-and-public-hosts.md) | CMS and public sites on separate apps/hosts |
| [0005](docs/02-architecture/adr/ADR-0005-block-content-as-versioned-json.md) | Versioned JSON block content |
| [0006](docs/02-architecture/adr/ADR-0006-one-vertical-per-tenant.md) | One vertical per tenant |
| [0007](docs/02-architecture/adr/ADR-0007-persian-rtl-first.md) | Persian, RTL, Jalali |
| [0008](docs/02-architecture/adr/ADR-0008-requests-as-form-submissions.md) | Requests are form submissions (no e-commerce) |
| [0009](docs/02-architecture/adr/ADR-0009-media-storage-behind-abstraction.md) | Local-disk media behind `IFileStorage` |
| [0010](docs/02-architecture/adr/ADR-0010-custom-domain-tls-via-reverse-proxy.md) | Custom-domain TLS via proxy (Proposed) |
| [0011](docs/02-architecture/adr/ADR-0011-blazor-interactive-server-for-cms.md) | Blazor InteractiveServer CMS |
| [0012](docs/02-architecture/adr/ADR-0012-plain-application-services.md) | Plain services, no mediator/repository |
| [0013](docs/02-architecture/adr/ADR-0013-sms-notifications-and-otp.md) | SMS owner notifications + OTP password reset in MVP |
| [0014](docs/02-architecture/adr/ADR-0014-cross-app-cache-invalidation.md) | Cross-app cache invalidation via DB log |
| [0015](docs/02-architecture/adr/ADR-0015-shop-vertical-and-online-payment.md) | Shop vertical and online payment |
| [0016](docs/02-architecture/adr/ADR-0016-image-processing.md) | Image processing with SkiaSharp |
| [0017](docs/02-architecture/adr/ADR-0017-windows-iis-host-and-kavenegar.md) | Windows/IIS host and Kavenegar |
| [0018](docs/02-architecture/adr/ADR-0018-reset-codes-in-memory.md) | Reset codes in memory |
| [0019](docs/02-architecture/adr/ADR-0019-buyer-sign-in.md) | Sign-in of buyers |
| [0020](docs/02-architecture/adr/ADR-0020-orders-made-by-staff.md) | Orders made by staff |
| [0021](docs/02-architecture/adr/ADR-0021-discounts-of-the-shop.md) | Discounts of the shop |
| [0022](docs/02-architecture/adr/ADR-0022-kept-data-in-memory-or-redis.md) | Kept data in memory or Redis |
| [0023](docs/02-architecture/adr/ADR-0023-studio-vertical-and-private-films.md) | Studio vertical and films by private link |
| [0024](docs/02-architecture/adr/ADR-0024-shops-with-and-without-fabric.md) | Shops with and without fabric |
| [0025](docs/02-architecture/adr/ADR-0025-clothing-shop.md) | Shop for clothing |
| [0027](docs/02-architecture/adr/ADR-0027-private-images.md) | Private images |
| [0028](docs/02-architecture/adr/ADR-0028-instalment-gateways.md) | Paying in instalments beside the card |

## Development

Commands: [AGENTS.md](AGENTS.md#commands-verified). First-run setup: [CLAUDE.md](CLAUDE.md#first-run-on-a-machine).

## Open decisions

Launch-blocking questions (Q-01, Q-02, Q-07, Q-08) are listed in [PRODUCT.md](docs/01-product/PRODUCT.md#assumptions-and-open-questions).
