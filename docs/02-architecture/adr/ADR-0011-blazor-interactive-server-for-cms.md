# ADR-0011: CMS Uses Blazor Web App with Interactive Server Rendering

- Status: Accepted (with a flagged risk)
- Date: 2026-12-12

## Context
The CMS is an authenticated, form- and editor-heavy admin app. Options: Interactive Server (SignalR circuits), Interactive WebAssembly (large first download, API layer needed), or Auto.

## Decision
- Use **Blazor Web App, global `InteractiveServer` render mode**, for the CMS. Modules' services are injected directly (no separate HTTP API in MVP); this removes an entire API/DTO layer.
- Static SSR is used for login/logout/account pages (Identity endpoints need cookie writes).
- Circuit resilience: enable reconnect UI in Persian, keep drafts auto-saved server-side (A-14), and limit per-circuit state (no large in-memory objects).
- Use a component library: **MudBlazor** (MIT) themed for RTL and Vazirmatn ([DESIGN-SYSTEM.md](../../03-design/DESIGN-SYSTEM.md)).
- Authorization on every component/page via `[Authorize(Policy=…)]`; services re-check tenant and permission (never trust the UI).

## Risk
Mobile/unstable connectivity in Iran may make long-lived WebSocket circuits flaky for editors. Mitigations: SignalR fallbacks to long polling, auto-save, and a spike (F-FND-06) to measure circuit stability on real Iranian ISPs before building heavy editor UI. If the spike fails, switch the CMS to Interactive WebAssembly + HTTP API via a new ADR (module services are already UI-agnostic, so this is a contained change).

## Consequences
- (+) Fastest development, smallest surface area, full-trust server-side calls.
- (−) Server memory per active editor; acceptable for the expected number of concurrent editors (small).
