# ADR-0006: One Vertical per Tenant; Modules Enabled by Vertical

- Status: Accepted
- Date: 2026-12-12

## Context
Two verticals ship first: `Bakery` and `CookingTeacher`. The brief does not say whether one tenant can combine them (see A-03, Q-17).

## Decision
- `Tenant.Vertical` is a single required enum value, set at provisioning and **immutable in MVP** (changing it later is a Super Admin data operation, not a feature).
- Vertical determines: enabled modules, available block types (`RequiredModule`), CMS navigation sections, available themes (`Theme.SupportedVerticals`), seeded starter pages and menus, and available `SubmissionType`s.
- `Core` features (pages, blocks, media, menus, SEO, domains, contact form, settings) are always on.
- Module enablement is a pure function of `Vertical` (`IVerticalCatalog`), not a per-tenant feature-flag table. Do not build a generic feature-flag system.
- A new vertical = new module project + registration in `IVerticalCatalog` + block definitions + seed template.

## Consequences
- (+) Simple mental model and test matrix.
- (−) A tenant wanting both verticals needs a future ADR (would turn `Vertical` into a set).
