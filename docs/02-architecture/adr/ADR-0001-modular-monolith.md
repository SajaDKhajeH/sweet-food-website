# ADR-0001: Modular Monolith with Two Deployables

- Status: Accepted
- Date: 2026-12-12

## Context
The platform targets shared infrastructure in Iran, is built and maintained by a very small team (with AI assistance), and has a clear but evolving domain (platform, content, media, forms, two verticals). Microservices would add operational cost (network, deployment, distributed data) with no benefit at this scale.

## Decision
Build a **modular monolith** on .NET 10 LTS. One solution, one database, many **module projects** with enforced dependency rules. Two **deployable web applications** share the modules:

- `Orak.Web.Public` — Razor Pages SSR, serves all tenant public websites.
- `Orak.Web.Cms` — Blazor Web App, serves the tenant CMS and the Super Admin area.

Module projects (full layout in [ARCHITECTURE.md](../ARCHITECTURE.md)): `Platform`, `Identity`, `Content`, `Media`, `Forms`, `Bakery`, `CookingTeacher`, plus `SharedKernel` and `Persistence`.

Rules:
1. A module may only reference `SharedKernel` and the modules explicitly allowed in the dependency matrix in ARCHITECTURE.md.
2. A module never touches another module's tables directly in code; it calls that module's public service interface or stores the foreign Id as a plain `Guid`.
3. Architecture tests (NetArchTest) enforce rules 1–2 in CI.

## Consequences
- (+) Simple deployment, transactions, debugging; low hosting cost.
- (+) Module boundaries keep the option to extract a module later without committing to it.
- (−) Discipline is required; mitigated by architecture tests.
- (−) Two deployables share one database and one set of Data Protection keys (see [ADR-0004](ADR-0004-separate-cms-and-public-hosts.md)).
