# ADR-0012: Plain Application Services, Direct EF Core, No Mediator or Generic Repository

- Status: Accepted
- Date: 2026-12-12

## Context
AI-assisted development benefits from simple, discoverable, uniform code. Premature abstraction (generic repositories, CQRS buses, MediatR, AutoMapper) adds indirection without payoff in a modular monolith on EF Core.

## Decision
- Each module exposes **application services** (e.g. `IProductService`) as plain classes behind interfaces **only** when called across modules or needing a test double. Services use `OrakDbContext` directly (no repository layer; `DbContext` already is a unit of work).
- No MediatR, no generic `IRepository<T>`, no AutoMapper. Mapping is explicit (small `ToDto()`/`ToEntity()` methods or extension methods).
- Results: expected failures return `Result<T>` (`SharedKernel`) with an `Error` (code + Persian-localizable message key); exceptions are for bugs and infrastructure faults.
- Validation: FluentValidation is **not** adopted; use DataAnnotations + a small `IValidatable` pattern in services for rules. (Revisit if rules grow complex.)
- Domain logic that has invariants (state transitions: `FormSubmission`, `Page`, `Subscription`, `TenantDomain`) lives in entity methods; everything else is service code.
- Background work: `IHostedService` + `Channel<T>` or a DB-backed outbox table for notifications. No Hangfire/Quartz in MVP.

See [CODING-STANDARDS.md](../../06-development/CODING-STANDARDS.md).

## Consequences
- (+) Less code, less to explain to each new Claude session.
- (−) Services depend on EF types; acceptable, tests use real SQL Server via Testcontainers.
